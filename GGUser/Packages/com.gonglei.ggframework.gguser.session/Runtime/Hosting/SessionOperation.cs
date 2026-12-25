using System;
using System.Threading;

namespace GGFramework.GGUser.Hosting
{
    internal interface ISessionOperationOwner
    {
        bool Current(SessionOperation operation);
        void Finished(SessionOperation operation,bool cancelled);
    }
    public sealed class SessionOperation : IDisposable
    {
        readonly ISessionOperationOwner owner;
        readonly Func<bool> ownerCurrent;
        readonly CancellationTokenSource cancellation=new CancellationTokenSource();
        bool finished;
        public long Revision {get;}
        public string Kind {get;}
        public CancellationToken Cancellation {get;}
        public bool IsFinished=>finished;
        internal SessionOperation(ISessionOperationOwner owner,long revision,string kind,Func<bool> ownerCurrent)
        {this.owner=owner;Revision=revision;Kind=kind;this.ownerCurrent=ownerCurrent;Cancellation=cancellation.Token;}
        public bool IsCurrent
        {
            get
            {
                if(finished||!owner.Current(this))return false;
                bool valid;
                try{valid=ownerCurrent==null||ownerCurrent();}
                catch{Cancel();throw;}
                if(!valid){Cancel();return false;}
                return !finished&&owner.Current(this);
            }
        }
        public bool Complete()
        {
            if(!IsCurrent)return false;
            Finish(false);return true;
        }
        public void Cancel(){if(!finished)Finish(true);}
        void Finish(bool cancelled)
        {
            // Verify affinity before mutating ownership; cancellation tokens may be observed by workers.
            owner.Current(this);
            finished=true;owner.Finished(this,cancelled);
            try{if(cancelled)cancellation.Cancel();}
            finally{cancellation.Dispose();}
        }
        public void Dispose(){Cancel();}
    }
}
