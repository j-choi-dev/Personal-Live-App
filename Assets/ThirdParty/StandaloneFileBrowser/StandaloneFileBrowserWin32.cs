#if UNITY_STANDALONE_WIN

using AOT;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace SFB
{
    /// <summary>
    /// Win32 API(comdlg32 / shell32) 기반 Windows 파일 브라우저
    /// </summary>
    /// <remarks>
    /// - System.Windows.Forms / Ookii.Dialogs 의존성 제거 → IL2CPP 빌드 대응
    /// - 기존 StandaloneFileBrowserWindows 대체용. IStandaloneFileBrowser 시그니처 동일
    /// - 폴더 선택은 SHBrowseForFolder 사용 (폴더 다중 선택 미지원)
    /// </remarks>
    public class StandaloneFileBrowserWin32 : IStandaloneFileBrowser
    {
        private const string LogTag = "[StandaloneFileBrowserWin32]";

        // 경로 버퍼 크기 (문자 수)
        private const int MultiSelectBufferLength = 65536;
        private const int SingleBufferLength = 4096;
        private const int MaxPath = 260;

        #region Win32 Constants
        private const int OFN_OVERWRITEPROMPT = 0x00000002;
        private const int OFN_HIDEREADONLY = 0x00000004;
        private const int OFN_NOCHANGEDIR = 0x00000008;     // 프로세스 현재 디렉터리 변경 방지 (Unity 상대 경로 보호)
        private const int OFN_ALLOWMULTISELECT = 0x00000200;
        private const int OFN_PATHMUSTEXIST = 0x00000800;
        private const int OFN_FILEMUSTEXIST = 0x00001000;
        private const int OFN_EXPLORER = 0x00080000;

        private const uint BIF_RETURNONLYFSDIRS = 0x00000001;
        private const uint BIF_EDITBOX = 0x00000010;
        private const uint BIF_NEWDIALOGSTYLE = 0x00000040;

        private const uint BFFM_INITIALIZED = 1;
        private const uint BFFM_SETSELECTIONW = 0x0400 + 103;   // WM_USER + 103
        #endregion

        #region Win32 Structs
        // IL2CPP 마샬링 안정성을 위해 문자열 필드는 전부 IntPtr로 직접 관리 (blittable 구조체)
        [StructLayout( LayoutKind.Sequential )]
        private struct OpenFileName
        {
            public int lStructSize;
            public IntPtr hwndOwner;
            public IntPtr hInstance;
            public IntPtr lpstrFilter;
            public IntPtr lpstrCustomFilter;
            public int nMaxCustFilter;
            public int nFilterIndex;
            public IntPtr lpstrFile;
            public int nMaxFile;
            public IntPtr lpstrFileTitle;
            public int nMaxFileTitle;
            public IntPtr lpstrInitialDir;
            public IntPtr lpstrTitle;
            public int Flags;
            public short nFileOffset;
            public short nFileExtension;
            public IntPtr lpstrDefExt;
            public IntPtr lCustData;
            public IntPtr lpfnHook;
            public IntPtr lpTemplateName;
            public IntPtr pvReserved;
            public int dwReserved;
            public int FlagsEx;
        }

        [StructLayout( LayoutKind.Sequential )]
        private struct BrowseInfo
        {
            public IntPtr hwndOwner;
            public IntPtr pidlRoot;
            public IntPtr pszDisplayName;
            public IntPtr lpszTitle;
            public uint ulFlags;
            public IntPtr lpfn;
            public IntPtr lParam;
            public int iImage;
        }

        private delegate int BrowseCallbackProc( IntPtr hwnd, uint msg, IntPtr lParam, IntPtr lpData );
        #endregion

        #region Win32 API
        [DllImport( "comdlg32.dll", EntryPoint = "GetOpenFileNameW" )]
        [return: MarshalAs( UnmanagedType.Bool )]
        private static extern bool GetOpenFileName( ref OpenFileName ofn );

        [DllImport( "comdlg32.dll", EntryPoint = "GetSaveFileNameW" )]
        [return: MarshalAs( UnmanagedType.Bool )]
        private static extern bool GetSaveFileName( ref OpenFileName ofn );

        [DllImport( "comdlg32.dll" )]
        private static extern int CommDlgExtendedError();

        [DllImport( "shell32.dll", EntryPoint = "SHBrowseForFolderW" )]
        private static extern IntPtr SHBrowseForFolder( ref BrowseInfo bi );

        [DllImport( "shell32.dll", EntryPoint = "SHGetPathFromIDListW" )]
        [return: MarshalAs( UnmanagedType.Bool )]
        private static extern bool SHGetPathFromIDList( IntPtr pidl, IntPtr pszPath );

        [DllImport( "user32.dll" )]
        private static extern IntPtr GetActiveWindow();

        [DllImport( "user32.dll", EntryPoint = "SendMessageW" )]
        private static extern IntPtr SendMessage( IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam );
        #endregion

        // 네이티브로 넘긴 콜백이 GC되지 않도록 static으로 보관
        private static readonly BrowseCallbackProc BrowseCallback = OnBrowseCallback;

        public string[] OpenFilePanel( string title, string directory, ExtensionFilter[] extensions, bool multiselect )
        {
            int bufferLength = multiselect ? MultiSelectBufferLength : SingleBufferLength;
            int flags = OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_HIDEREADONLY | OFN_NOCHANGEDIR;
            if( multiselect )
            {
                flags |= OFN_ALLOWMULTISELECT;
            }

            var allocated = new List<IntPtr>();
            try
            {
                IntPtr fileBuffer = AllocBuffer( bufferLength, string.Empty, allocated );
                var ofn = CreateOpenFileName( title, directory, extensions, fileBuffer, bufferLength, flags, allocated );

                if( GetOpenFileName( ref ofn ) == false )
                {
                    LogDialogError( nameof( OpenFilePanel ) );
                    return new string[0];
                }
                return ParseFileBuffer( fileBuffer );
            }
            finally
            {
                FreeAll( allocated );
            }
        }

        public void OpenFilePanelAsync( string title, string directory, ExtensionFilter[] extensions, bool multiselect, Action<string[]> cb )
        {
            cb?.Invoke( OpenFilePanel( title, directory, extensions, multiselect ) );
        }

        public string[] OpenFolderPanel( string title, string directory, bool multiselect )
        {
            if( multiselect )
            {
                Debug.LogWarning( $"{LogTag} Folder multiselect is not supported. Single folder will be returned." );
            }

            var allocated = new List<IntPtr>();
            IntPtr pidl = IntPtr.Zero;
            try
            {
                var bi = new BrowseInfo
                {
                    hwndOwner = GetActiveWindow(),
                    pszDisplayName = AllocBuffer( MaxPath, string.Empty, allocated ),
                    lpszTitle = ToHGlobal( title, allocated ),
                    ulFlags = BIF_RETURNONLYFSDIRS | BIF_NEWDIALOGSTYLE | BIF_EDITBOX,
                    lpfn = Marshal.GetFunctionPointerForDelegate( BrowseCallback ),
                    // 초기 폴더 경로 → BFFM_INITIALIZED 콜백에서 선택 처리
                    lParam = ToHGlobal( NormalizeDirectory( directory ), allocated )
                };

                pidl = SHBrowseForFolder( ref bi );
                if( pidl == IntPtr.Zero )
                {
                    // 사용자 취소
                    return new string[0];
                }

                IntPtr pathBuffer = AllocBuffer( MaxPath, string.Empty, allocated );
                if( SHGetPathFromIDList( pidl, pathBuffer ) == false )
                {
                    Debug.LogError( $"{LogTag} Failed to resolve selected folder path." );
                    return new string[0];
                }
                return new[] { Marshal.PtrToStringUni( pathBuffer ) };
            }
            finally
            {
                if( pidl != IntPtr.Zero )
                {
                    Marshal.FreeCoTaskMem( pidl );
                }
                FreeAll( allocated );
            }
        }

        public void OpenFolderPanelAsync( string title, string directory, bool multiselect, Action<string[]> cb )
        {
            cb?.Invoke( OpenFolderPanel( title, directory, multiselect ) );
        }

        public string SaveFilePanel( string title, string directory, string defaultName, ExtensionFilter[] extensions )
        {
            int flags = OFN_EXPLORER | OFN_OVERWRITEPROMPT | OFN_PATHMUSTEXIST | OFN_HIDEREADONLY | OFN_NOCHANGEDIR;

            var allocated = new List<IntPtr>();
            try
            {
                IntPtr fileBuffer = AllocBuffer( SingleBufferLength, defaultName ?? string.Empty, allocated );
                var ofn = CreateOpenFileName( title, directory, extensions, fileBuffer, SingleBufferLength, flags, allocated );
                // 확장자 미입력 시 첫 번째 필터의 확장자를 자동 부여
                ofn.lpstrDefExt = ToHGlobal( GetDefaultExtension( extensions ), allocated );

                if( GetSaveFileName( ref ofn ) == false )
                {
                    LogDialogError( nameof( SaveFilePanel ) );
                    return string.Empty;
                }
                return Marshal.PtrToStringUni( fileBuffer );
            }
            finally
            {
                FreeAll( allocated );
            }
        }

        public void SaveFilePanelAsync( string title, string directory, string defaultName, ExtensionFilter[] extensions, Action<string> cb )
        {
            cb?.Invoke( SaveFilePanel( title, directory, defaultName, extensions ) );
        }

        private static OpenFileName CreateOpenFileName( string title, string directory, ExtensionFilter[] extensions, IntPtr fileBuffer, int bufferLength, int flags, List<IntPtr> allocated )
        {
            return new OpenFileName
            {
                lStructSize = Marshal.SizeOf( typeof( OpenFileName ) ),
                hwndOwner = GetActiveWindow(),
                lpstrFilter = ToHGlobal( BuildFilter( extensions ), allocated ),
                nFilterIndex = 1,
                lpstrFile = fileBuffer,
                nMaxFile = bufferLength,
                lpstrInitialDir = ToHGlobal( NormalizeDirectory( directory ), allocated ),
                lpstrTitle = ToHGlobal( title, allocated ),
                Flags = flags
            };
        }

        /// <summary>
        /// Win32 필터 문자열 생성. 형식: "이름\0*.a;*.b\0이름\0*.c\0\0"
        /// </summary>
        private static string BuildFilter( ExtensionFilter[] extensions )
        {
            if( extensions == null || extensions.Length == 0 )
            {
                return "All Files\0*.*\0\0";
            }

            var sb = new StringBuilder();
            foreach( var filter in extensions )
            {
                var patterns = ( filter.Extensions ?? new string[0] )
                    .Where( ext => string.IsNullOrWhiteSpace( ext ) == false )
                    .Select( ext => ext == "*" ? "*.*" : $"*.{ext.TrimStart( '.' )}" )
                    .ToArray();

                string pattern = patterns.Length > 0 ? string.Join( ";", patterns ) : "*.*";

                // 표시 이름이 비어 있으면 Win32가 필터 목록의 끝으로 인식하므로 반드시 채워야 함
                // (StandaloneFileBrowser의 string extension 오버로드는 Name을 ""로 넘김)
                string displayPattern = pattern.Replace( ";", ", " );
                string displayName = string.IsNullOrWhiteSpace( filter.Name )
                    ? displayPattern
                    : $"{filter.Name} ({displayPattern})";

                sb.Append( displayName ).Append( '\0' ).Append( pattern ).Append( '\0' );
            }
            sb.Append( '\0' );
            return sb.ToString();
        }

        private static string GetDefaultExtension( ExtensionFilter[] extensions )
        {
            if( extensions == null || extensions.Length == 0 || extensions[0].Extensions == null )
            {
                return null;
            }

            string ext = extensions[0].Extensions.FirstOrDefault( e => string.IsNullOrWhiteSpace( e ) == false && e != "*" );
            return ext?.TrimStart( '.' );
        }

        /// <summary>
        /// 초기 디렉터리를 절대 경로로 변환 (원본 SFB의 GetDirectoryPath와 동일하게 상대 경로 대응)
        /// </summary>
        private static string NormalizeDirectory( string directory )
        {
            if( string.IsNullOrWhiteSpace( directory ) )
            {
                return null;
            }

            try
            {
                string fullPath = Path.GetFullPath( directory );

                // 드라이브 루트("C:\")는 끝 구분자를 유지해야 함 ("C:"는 드라이브 상대 경로가 됨)
                if( Path.GetPathRoot( fullPath ) == fullPath )
                {
                    return fullPath;
                }
                return fullPath.TrimEnd( '\\', '/' );
            }
            catch( Exception e )
            {
                Debug.LogWarning( $"{LogTag} Invalid directory: {directory}. {e.Message}" );
                return null;
            }
        }

        /// <summary>
        /// 결과 버퍼 파싱.
        /// 단일 선택: "C:\dir\file.ext\0\0"
        /// 다중 선택: "C:\dir\0file1.ext\0file2.ext\0\0"
        /// </summary>
        private static string[] ParseFileBuffer( IntPtr buffer )
        {
            var parts = new List<string>();
            IntPtr cursor = buffer;

            while( true )
            {
                string part = Marshal.PtrToStringUni( cursor );
                if( string.IsNullOrEmpty( part ) )
                {
                    break;
                }
                parts.Add( part );
                cursor = IntPtr.Add( cursor, ( part.Length + 1 ) * sizeof( char ) );
            }

            if( parts.Count <= 1 )
            {
                return parts.ToArray();
            }

            string baseDirectory = parts[0];
            return parts.Skip( 1 ).Select( fileName => Path.Combine( baseDirectory, fileName ) ).ToArray();
        }

        private static IntPtr AllocBuffer( int lengthInChars, string initialValue, List<IntPtr> allocated )
        {
            int bytes = lengthInChars * sizeof( char );
            IntPtr buffer = Marshal.AllocHGlobal( bytes );
            allocated.Add( buffer );

            // 0으로 초기화
            Marshal.Copy( new byte[bytes], 0, buffer, bytes );

            if( string.IsNullOrEmpty( initialValue ) == false )
            {
                int copyLength = Math.Min( initialValue.Length, lengthInChars - 1 );
                Marshal.Copy( initialValue.ToCharArray(), 0, buffer, copyLength );
            }
            return buffer;
        }

        private static IntPtr ToHGlobal( string value, List<IntPtr> allocated )
        {
            if( string.IsNullOrEmpty( value ) )
            {
                return IntPtr.Zero;
            }

            // StringToHGlobalUni는 문자열 중간의 '\0'까지 그대로 복사 (필터 문자열용)
            IntPtr ptr = Marshal.StringToHGlobalUni( value );
            allocated.Add( ptr );
            return ptr;
        }

        private static void FreeAll( List<IntPtr> allocated )
        {
            foreach( IntPtr ptr in allocated )
            {
                Marshal.FreeHGlobal( ptr );
            }
            allocated.Clear();
        }

        private static void LogDialogError( string method )
        {
            // 0 = 사용자 취소, 그 외 = 실제 오류
            int error = CommDlgExtendedError();
            if( error != 0 )
            {
                Debug.LogError( $"{LogTag} {method} failed. CommDlgExtendedError=0x{error:X4}" );
            }
        }

        // IL2CPP에서 네이티브 콜백은 static + MonoPInvokeCallback 필수
        [MonoPInvokeCallback( typeof( BrowseCallbackProc ) )]
        private static int OnBrowseCallback( IntPtr hwnd, uint msg, IntPtr lParam, IntPtr lpData )
        {
            if( msg == BFFM_INITIALIZED && lpData != IntPtr.Zero )
            {
                SendMessage( hwnd, BFFM_SETSELECTIONW, new IntPtr( 1 ), lpData );
            }
            return 0;
        }
    }
}

#endif
