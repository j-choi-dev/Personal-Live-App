using StudioNetworkSDK.Domain;
using System;
using UnityEngine;

namespace StudioNetworkSDK.Infrastructure
{
    public class FaceLinkDeviceInfo : IFaceLinkDeviceInfoDomain
    {
        private const string DeviceIdKey = "FaceLink.DeviceId";
        public Guid DeviceId { get; }
        public string DeviceName { get; }

        public FaceLinkDeviceInfo()
        {
            DeviceId = LoadOrCreateDeviceId();
            DeviceName = SystemInfo.deviceName;     //iOS 16+는 권한 없이 "iPhone"으로만 나옴 
        }
        
        /// <summary>
        /// 저장된 id를 읽고 없거나 깨졌으면 새로 만들어서 저장
        /// </summary>
        private Guid LoadOrCreateDeviceId()
        {
            string saved = PlayerPrefs.GetString(DeviceIdKey, string.Empty);
            if(Guid.TryParse(saved, out Guid id))
            {
                return id;
            }

            id = Guid.NewGuid();
            PlayerPrefs.SetString(DeviceIdKey, id.ToString());
            PlayerPrefs.Save();
            return id;
        }
    }
}
