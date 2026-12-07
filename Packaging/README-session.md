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

The exported package contains hosted lifecycle code only. Native SDK bridges,
simulation, legacy singleton facades and payment routing remain in their original
project. Do not import a second copy of the same lifecycle sources alongside the
package. This preview is unpublished; retain the complete source/archive receipt
and verify the actual host and target platforms.
