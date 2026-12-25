# GGUser hosted session lifecycle

SessionLifecycle<TState> is an instance-owned lifecycle shared with the original
UserSystem and UserManager state machines. Configure their original states and
callbacks, then use ChangeState; Core retains the original transition behavior.

Begin(kind, ownerCurrent) supersedes and cancels the previous SessionOperation.
Use its Cancellation token for in-flight work and poll IsCurrent while waiting.
Complete claims a current operation once; Dispose cancels unfinished work.
Owner invalidation, supersession and lifecycle disposal cancel owned work.
Cancellation callbacks may reenter; a returned operation must still be checked.
Use lifecycle methods on the constructing thread. Tokens may be observed by workers.

No identity, cookie, credentials, gateway request, persistence or payment policy
is supplied. A completed operation is not authentication. Hosts must validate
server identities and expiry, persist accepted records, and gate save access.
Operation names should be fixed labels, never credentials or personal data.

Install Core #v0.4.0-preview.3, then install the following Git package.

    https://github.com/gonglei007/GGFramework-GGUser.git?path=/GGUser/Packages/com.gonglei.ggframework.gguser.session#session-v0.1.0-preview.2

Reference GGFramework.GGUser.Hosting in assemblies that use SessionLifecycle or
SessionOperation. Upgrade Channels to preview.2 in the same manifest change.
Channels preview.1 embeds these types and must not be installed alongside Session.
This package has no dependency on channel SDKs, HTTP clients or authentication.
