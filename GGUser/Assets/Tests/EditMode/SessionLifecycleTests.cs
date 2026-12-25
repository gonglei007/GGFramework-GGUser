using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GGFramework.GGUser.Hosting;
using NUnit.Framework;

namespace GGFramework.GGUser.Tests
{
    public class SessionLifecycleTests
    {
        [Test]
        public void HostingHasOneOwnerAndNoChannelDependency()
        {
            var hosting = typeof(SessionOperation).Assembly;
            var channels = typeof(GGFramework.GGUser.Channels.ChannelSdkSession).Assembly;
            Assert.AreEqual("GGFramework.GGUser.Hosting", hosting.GetName().Name);
            Assert.AreSame(hosting, typeof(SessionLifecycle<Phase>).Assembly);
            Assert.IsTrue(Array.Exists(channels.GetReferencedAssemblies(), a => a.Name == hosting.GetName().Name));
            Assert.IsFalse(Array.Exists(hosting.GetReferencedAssemblies(), a => a.Name == channels.GetName().Name));
            Assert.IsFalse(Array.Exists(channels.GetTypes(), t => t.Namespace == "GGFramework.GGUser.Hosting"));
        }

        enum Phase {None,Checking,Ready}
        [Test] public void Transitions_KeepCoreOrderAndSuppressSameState()
        {
            var trace=new List<string>();using(var life=new SessionLifecycle<Phase>())
            {
                life.Configure(Phase.None,onExit:()=>trace.Add("exit"));
                life.Configure(Phase.Ready,onEnter:()=>trace.Add("enter"));
                life.ChangeState(Phase.None);life.StateChanged+=(a,b)=>trace.Add("event");
                Assert.IsTrue(life.ChangeState(Phase.Ready));Assert.IsFalse(life.ChangeState(Phase.Ready));
                Assert.That(trace,Is.EqualTo(new[]{"exit","enter","event"}));Assert.AreEqual(2,life.TransitionCount);
            }
        }
        [Test] public void Completion_IsSingleClaim_AndDoesNotMeanAuthentication()
        {
            using(var life=new SessionLifecycle<Phase>())
            {
                using(var op=life.Begin("login"))
                {Assert.IsTrue(op.Complete());Assert.IsFalse(op.Complete());Assert.IsFalse(op.Cancellation.IsCancellationRequested);}
                Assert.AreEqual(Phase.None,life.Current);Assert.AreEqual(1,life.CompletedCount);Assert.AreEqual(0,life.ActiveCount);
            }
        }
        [Test] public void Supersession_CancelsOnlyPrevious_AndStaleDisposeCannotCancelLatest()
        {
            using(var life=new SessionLifecycle<Phase>())
            {
                var old=life.Begin("session");var next=life.Begin("login");
                Assert.IsTrue(old.Cancellation.IsCancellationRequested);old.Dispose();
                Assert.IsTrue(next.IsCurrent);Assert.IsFalse(old.Complete());Assert.IsTrue(next.Complete());
                Assert.AreEqual(1,life.CancelledCount);Assert.AreEqual(1,life.CompletedCount);
            }
        }
        [Test] public void OwnerInvalidation_CancelsExactlyOnce()
        {
            bool live=true;int aborted=0;
            using(var life=new SessionLifecycle<Phase>())using(var op=life.Begin("login",()=>live))
            {
                op.Cancellation.Register(()=>aborted++);live=false;
                Assert.IsFalse(op.IsCurrent);Assert.IsFalse(op.IsCurrent);op.Dispose();
                Assert.AreEqual(1,aborted);Assert.AreEqual(1,life.CancelledCount);Assert.AreEqual(0,life.ActiveCount);
            }
        }
        [Test] public void ThrowingOwnerPredicate_CancelsBeforePropagating()
        {
            using(var life=new SessionLifecycle<Phase>())using(var op=life.Begin("session",()=>throw new InvalidOperationException("owner")))
            {Assert.Throws<InvalidOperationException>(()=>{var ignored=op.IsCurrent;});Assert.IsTrue(op.Cancellation.IsCancellationRequested);Assert.AreEqual(0,life.ActiveCount);}
        }
        [Test] public void ReentrantCancellation_PreservesTheNewestOperation()
        {
            using(var life=new SessionLifecycle<Phase>())
            {
                var old=life.Begin("old");SessionOperation newest=null;
                old.Cancellation.Register(()=>newest=life.Begin("reentrant"));
                var superseded=life.Begin("middle");
                Assert.IsFalse(superseded.IsCurrent);Assert.IsTrue(superseded.Cancellation.IsCancellationRequested);
                Assert.IsTrue(newest.IsCurrent);Assert.IsTrue(newest.Complete());Assert.AreEqual(2,life.CancelledCount);
            }
        }
        [Test] public void Dispose_ClosesBeforeCallbacks_AndReleasesEvenWhenCallbackThrows()
        {
            var life=new SessionLifecycle<Phase>();var op=life.Begin("login");
            op.Cancellation.Register(()=>{Assert.Throws<ObjectDisposedException>(()=>life.Begin("late"));throw new InvalidOperationException("callback");});
            Assert.Throws<AggregateException>(()=>life.Dispose());Assert.IsTrue(life.IsDisposed);Assert.AreEqual(0,life.ActiveCount);
            Assert.IsTrue(op.Cancellation.IsCancellationRequested);life.Dispose();
        }
        [Test] public void WrongThreadCannotMutateOwnership()
        {
            using(var life=new SessionLifecycle<Phase>())using(var op=life.Begin("session"))
            {
                var error=Task.Run(()=>{try{op.Cancel();return (Exception)null;}catch(Exception e){return e;}}).GetAwaiter().GetResult();
                Assert.IsInstanceOf<InvalidOperationException>(error);Assert.IsTrue(op.IsCurrent);Assert.IsFalse(op.Cancellation.IsCancellationRequested);op.Complete();
            }
        }
        [Test] public void RepeatedScopes_DrainExactly_AndBadInputDoesNotSupersede()
        {
            using(var life=new SessionLifecycle<Phase>())
            {
                using(var initial=life.Begin("first")){Assert.Throws<ArgumentException>(()=>life.Begin(""));Assert.IsTrue(initial.IsCurrent);}
                for(int i=0;i<2000;i++)using(var op=life.Begin("session")){if(i%2==0)op.Complete();}
                Assert.AreEqual(2001,life.BegunCount);Assert.AreEqual(1000,life.CompletedCount);Assert.AreEqual(1001,life.CancelledCount);Assert.AreEqual(0,life.ActiveCount);
            }
        }
    }
}
