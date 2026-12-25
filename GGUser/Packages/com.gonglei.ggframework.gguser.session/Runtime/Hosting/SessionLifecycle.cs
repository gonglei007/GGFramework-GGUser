using System;
using System.Threading;
using GGFramework.Core;

namespace GGFramework.GGUser.Hosting
{
    // An instance-scoped lifecycle shared by hosted accounts and legacy SDK state machines.
    // It never decides whether an identity is authenticated or may write player data.
    public sealed class SessionLifecycle<TState> : IDisposable, ISessionOperationOwner where TState : struct
    {
        readonly StateMachine<TState> machine=new StateMachine<TState>();
        readonly int ownerThread=Thread.CurrentThread.ManagedThreadId;
        SessionOperation active;
        bool disposed;
        public long Revision {get;private set;}
        public long BegunCount {get;private set;}
        public long CompletedCount {get;private set;}
        public long CancelledCount {get;private set;}
        public long TransitionCount {get;private set;}
        public int ActiveCount=>active==null?0:1;
        public bool IsDisposed=>disposed;
        public TState Current=>machine.Current;
        public event Action<TState,TState> StateChanged;
        public SessionLifecycle()
        {machine.StateChanged+=(previous,next)=>{TransitionCount++;StateChanged?.Invoke(previous,next);};}
        void ThreadCheck()
        {if(Thread.CurrentThread.ManagedThreadId!=ownerThread)throw new InvalidOperationException("Use the session lifecycle on its owner thread.");}
        void Alive()
        {ThreadCheck();if(disposed)throw new ObjectDisposedException(nameof(SessionLifecycle<TState>));}
        public void Configure(TState state,Action onEnter=null,Action onExit=null,Action<float> onUpdate=null)
        {Alive();machine.Configure(state,onEnter,onExit,onUpdate);}
        public bool ChangeState(TState state){Alive();return machine.ChangeState(state);}
        public void Update(float deltaTime){Alive();machine.Update(deltaTime);}
        public SessionOperation Begin(string kind,Func<bool> ownerCurrent=null)
        {
            Alive();if(string.IsNullOrEmpty(kind))throw new ArgumentException("An operation kind is required.",nameof(kind));
            var previous=active;var next=new SessionOperation(this,++Revision,kind,ownerCurrent);
            // Publish before cancellation. A cancellation callback may begin a newer operation.
            active=next;BegunCount++;
            try{previous?.Cancel();}
            catch{next.Cancel();throw;}
            return next;
        }
        public void CancelActive(){ThreadCheck();active?.Cancel();}
        bool ISessionOperationOwner.Current(SessionOperation operation)
        {ThreadCheck();return !disposed&&ReferenceEquals(active,operation);}
        void ISessionOperationOwner.Finished(SessionOperation operation,bool cancelled)
        {
            ThreadCheck();if(ReferenceEquals(active,operation))active=null;
            if(cancelled)CancelledCount++;else CompletedCount++;
        }
        public void Dispose()
        {
            ThreadCheck();if(disposed)return;disposed=true;
            try{CancelActive();}finally{machine.Clear();StateChanged=null;}
        }
    }
}
