namespace LiveAppCore.Editor.Domain
{
    /// <summary>
    /// 에디터 (RomBuild / 환경 설정 메뉴) 에서 사용하는 Scripting Define Symbol
    /// </summary>
    public static class EditorSymbolConstValue
    {
        /// <summary>
        /// PC 단독 실행 (같은 프로세스 안의 OBS Agent 사용) 빌드 심볼
        /// </summary>
        public const string LiveAppStandalone = "LIVEAPP_STANDALONE";
    }
}
