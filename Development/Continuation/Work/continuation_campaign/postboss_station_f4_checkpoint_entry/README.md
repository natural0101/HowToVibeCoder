# Native checkpoint entry correction

Frozen123955 proved F4 postboss station refill (HP83/charges2→nativeE→100/3), but overallSTOPPED: explicitCheckpoint enteredPause without checkpointing=true. Existing pause guard then froze its coroutine and blocked UIclick, until outer wrapper exited. Auto checkpoints had previously established the flag.

Sibling centralizes auto/direct entry in idempotent BeginCheckpoint: flag, neutral input, interruptedplan, and16s checkpoint deadline. An additional16s wall-clock timeout covers paused failures, while original60s auto checkpoint/78s hard driver/180s Editor ceilings remain. No gameplay mutations or fixture saves. Native combat/refill/Continue unchanged; save remains actual Pause button input and readback. Old123955 sources/receipts frozen.

Require new live native PauseSave completion and owner-state restore before accepting the checkpoint fix. Managed exact-iterator tests reproduce old direct-entry stall, preserve old automatic success, and check new both paths, neutral controls and timeout. No Unity launched by worker.
