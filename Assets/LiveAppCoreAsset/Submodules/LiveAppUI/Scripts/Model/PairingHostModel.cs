using System;
using System.Collections.Generic;
using StudioNetworkSDK.Application;
using StudioNetworkSDK.Domain;
using System.Text;
using UniRx;

namespace LiveAppUI.Model
{
    public class PairingHostModel : IPairingHostModel, IDisposable
    {
        // 라벨데이터 empty처리 문자열
        private const string EmptyText = "-";
        private const string EmptyCodeText = "------";
        private const string EmptyNetworkText = "No Network";

        private IFaceLinkHostContext _context;
        private int _controlPort = FaceLinkPorts.DefaultControlPort;
        private int _dataPort = FaceLinkPorts.DefaultDataPort;
        private CompositeDisposable _disposables = new CompositeDisposable();

        private ReactiveProperty<PairingHostStatus> _status
            = new ReactiveProperty<PairingHostStatus>();
        public IReadOnlyReactiveProperty<PairingHostStatus> Status => _status;

        private ReactiveProperty<string> _qrText = new ReactiveProperty<string>();
        public IReadOnlyReactiveProperty<string> QRText => _qrText;

        private ReactiveProperty<bool> _isQRBlurred = new ReactiveProperty<bool>();
        public IReadOnlyReactiveProperty<bool> IsQRBlurred => _isQRBlurred;

        private ReactiveProperty<string> _addressText = new ReactiveProperty<string>();
        public IReadOnlyReactiveProperty<string> AddressText => _addressText;

        private ReactiveProperty<string> _codeText = new ReactiveProperty<string>();
        public IReadOnlyReactiveProperty<string> CodeText => _codeText;

        private ReactiveProperty<string> _deviceNameText = new ReactiveProperty<string>();
        public IReadOnlyReactiveProperty<string> DeviceNameText => _deviceNameText;

        public PairingHostModel (IFaceLinkHostContext context)
        {
            _context = context;

            //Bindings...
        }

        //---------------------------<implements>
        public void Start()
        {

        }
        
        public void Stop()
        {

        }
        
        public void Disconnect()
        {

        }
        
        public void RegenerateCode()
        {

        }

        public void Dispose()
        {

        }
        //---------------------------</implements>


        //convert methods...

        private PairingHostStatus ToStatus(FaceLinkConnectionState state, bool isReceivingFrames, bool isFaceDetected)
        {
            switch (state)
            { }

        }
        //private string ToQRText()
        //private string ToAddressText()
        //private string ToCodeText()
    }
}
