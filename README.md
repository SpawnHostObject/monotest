# TestMod

A minimal test mod that proves we can safely execute code on Unity's main thread after injection.

## What it does

1. `Bootstrap.Init()` is called by the injector from a background thread.
2. It submits a task to `MainThreadDispatcher`, which waits for Unity's main thread.
3. Once on the main thread, it creates a `GameObject` (`TestMod_MainThreadTest`) and marks it `DontDestroyOnLoad`.
4. Everything is logged to `%TEMP%\TestMod-MainThreadTest.txt`.

## How it works

- **`MainThreadDispatcher`** — subscribes to `Application.logMessageReceived` to grab Unity's `SynchronizationContext` from a real main-thread callback. Tasks posted before the context is captured are queued and flushed once it's ready.
- **`Bootstrap.Init()`** — entry point called by the injector. Posts a task that creates the test `GameObject`.
- **`TestModLog`** — simple thread-safe file logger (writes to `%TEMP%\TestMod-MainThreadTest.txt`).

## Output

On success the log ends with:
