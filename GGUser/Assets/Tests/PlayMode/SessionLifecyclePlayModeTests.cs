using System.Collections;
using System.Reflection;
using GGFramework.GGUser.Hosting;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GGFramework.GGUser.Tests
{
    public class SessionLifecyclePlayModeTests
    {
        static SessionLifecycle<T> Lifecycle<T>(object owner) where T:struct
            =>(SessionLifecycle<T>)owner.GetType().GetField("fsm",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(owner);
        [UnityTest] public IEnumerator DestroyManager_DetachesCapturedOwnerAndDisposesLifecycle()
        {
            SingletonLifetime.IsQuitting=false;var owner=UserSystem.Instance;
            int before=owner.onEvent?.GetInvocationList().Length??0;
            var host=new GameObject("owned manager teardown");var manager=host.AddComponent<UserManager>();
            var life=Lifecycle<UserManager.States>(manager);
            try
            {
                manager.Init("teardown");
                Assert.AreEqual(before+1,owner.onEvent?.GetInvocationList().Length??0);
                Object.Destroy(host);yield return null;
                Assert.IsTrue(life.IsDisposed);Assert.AreEqual(0,life.ActiveCount);
                Assert.AreEqual(before,owner.onEvent?.GetInvocationList().Length??0);
            }
            finally{if(host)Object.DestroyImmediate(host);SingletonLifetime.IsQuitting=false;}
        }
        [UnityTest] public IEnumerator DestroySDKOwner_DetachesNativeCallbackAndSkipsDelayedState()
        {
            SingletonLifetime.IsQuitting=false;
            int before=NativeLuaBridge.onNativeCallUnity?.GetInvocationList().Length??0;
            var host=new GameObject("owned SDK teardown");var owner=host.AddComponent<UserSystem>();
            var life=Lifecycle<UserSystem.States>(owner);
            try
            {
                Assert.AreEqual(before+1,NativeLuaBridge.onNativeCallUnity?.GetInvocationList().Length??0);
                owner.ChangeState(UserSystem.States.SDKInited,.1f);
                Object.Destroy(host);yield return null;
                Assert.IsTrue(life.IsDisposed);
                Assert.AreEqual(before,NativeLuaBridge.onNativeCallUnity?.GetInvocationList().Length??0);
                SingletonLifetime.IsQuitting=false;
                yield return new WaitForSeconds(.2f);
                Assert.AreEqual(UserSystem.States.None,life.Current);
            }
            finally{if(host)Object.DestroyImmediate(host);SingletonLifetime.IsQuitting=false;}
        }
    }
}
