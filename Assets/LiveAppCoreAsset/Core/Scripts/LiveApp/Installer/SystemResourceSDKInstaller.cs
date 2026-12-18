using LiveAppUI.Model;
using StudioResourceSDK.Application;
using StudioResourceSDK.Domain;
using StudioResourceSDK.Infrastructure;
using StudioSystemSDK.Domain;
using StudioSystemSDK.Infrastructure;
using System;
using UnityEngine;
using Zenject;


namespace StudioResourceSDK.Installer
{
    public class SystemResourceSDKInstaller : MonoInstaller
    {
        [SerializeField] private TransformChannelSettings _transformChannelSettings = null;

        public override void InstallBindings()
        {
            Container
                .Bind<ISceneResourceListContext>()
                .To<SceneResourceListContext>()
                .AsSingle()
                .NonLazy();

            Container
                .Bind<IResourceServerConfigContext>()
                .To<ResourceConfigContext>()
                .AsSingle();

            Container
                .Bind<IResourceTableContext>()
                .To<ResourceTableContext>()
                .AsSingle();

            Container
                .Bind<IResourceLoadContext>()
                .To<ResourceLoadContext>()
                .AsSingle();

            Container
                .Bind<IResourceEventApplicationContext>()
                .To< ResourceEventApplicationContext >()
                .AsSingle();

            Container
                .Bind<ISceneResourceLifecycleContext>()
                .To<SceneResourceLifecycleContext>()
                .AsSingle();

            Container
                .Bind<IResourcePickContext>()
                .To<ResourcePickContext>()
                .AsSingle();

            Container
                .Bind<IResourceConfigParseDomain>()
                .To<ResourceConfigParser>()
                .AsSingle();

            Container
                .Bind<ITransformInspectorContext>()
                .To<TransformInspectorContext>()
                .AsSingle();

            Container
                .Bind<ITransformChannelSettings>()
                .FromInstance(_transformChannelSettings);

            Container
                .Bind<IResourceTableLoadDomain>()
#if !UNITY_EDITOR_WIN && (UNITY_IOS || UNITY_IPHONE) 
                .To<iOSGoogleSheetLoader>()
#elif UNITY_EDITOR_WIN || !(UNITY_IOS || UNITY_IPHONE)
                .To<StandaloneGoogleSheetLoader>()
#endif
                .AsSingle();
            Container
                .Bind<IResourceDataParseDomain>()
                .To<ResourceDataParser>()
                .AsSingle();
            Container
                .Bind<IResourceDownloadDomain>()
                .To<S3CloudResourceDownloader>()
                .AsSingle();
            Container
                .Bind<ICloudConfigParseDomain>()
                .To<CloudConfigParser>()
                .AsSingle();
            Container
                .Bind<ISceneResourceListDomain>()
                .To<SceneResourceList>()
                .AsSingle();
            Container
                .Bind<ISceneGimmickListDomain>()
                .To<SceneGimmickList>()
                .AsSingle();
            Container
                .Bind<IResourceDestroyDomain>()
                .To<SceneResourceDestroyer>()
                .AsSingle();
            Container
                .Bind<IResourcePickDomain>()
                .To<SceneResourcePicker>()
                .AsSingle();
        }
    }
}
