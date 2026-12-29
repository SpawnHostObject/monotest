
using System;
using System.IO;
using System.Threading;
using System.Collections.Concurrent;
using UnityEngine;

namespace TestMod
{
    public static class TestModLog
    {
        private static readonly object LockObject = new object();

        public static readonly string PathName = Path.Combine(
            Path.GetTempPath(),
            "TestMod-MainThreadTest.txt"
        );

        public static void Write(string message)
        {
            try
            {
                lock (LockObject)
                {
                    File.AppendAllText(
                        PathName,
                        DateTime.Now.ToString("O") +
                        " | " + message +
                        Environment.NewLine
                    );
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex);
            }
        }
    }

    public static class MainThreadDispatcher
    {
        private static readonly object Gate = new object();

        private static readonly ConcurrentQueue<Action> Pending =
            new ConcurrentQueue<Action>();

        private static SynchronizationContext _context;
        private static int _mainThreadId;
        private static bool _subscribed;

        private static readonly Application.LogCallback Handler =
            OnMainThreadLog;

        public static bool IsReady
        {
            get
            {
                lock (Gate)
                    return _context != null;
            }
        }

        public static void Initialize()
        {
            lock (Gate)
            {
                if (_context != null || _subscribed)
                    return;

                _subscribed = true;
            }

            try
            {
                Application.logMessageReceived += Handler;

                TestModLog.Write(
                    "Waiting for Unity main-thread callback."
                );
            }
            catch (Exception ex)
            {
                lock (Gate)
                    _subscribed = false;

                TestModLog.Write(
                    "Dispatcher initialization failed: " + ex
                );

                throw;
            }
        }

        private static void OnMainThreadLog(
            string message,
            string stackTrace,
            LogType type)
        {
            SynchronizationContext context =
                SynchronizationContext.Current;

            if (context == null)
            {
                TestModLog.Write(
                    "Main-thread callback had no synchronization context."
                );
                return;
            }

            lock (Gate)
            {
                if (_context != null)
                    return;

                _context = context;

                _mainThreadId =
                    Thread.CurrentThread.ManagedThreadId;

                _subscribed = false;
            }

            Application.logMessageReceived -= Handler;

            TestModLog.Write(
                "MAIN THREAD ACQUIRED. Thread ID: " +
                _mainThreadId
            );

            Action action;

            while (Pending.TryDequeue(out action))
                Schedule(context, action);
        }

        public static void Post(Action action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            SynchronizationContext context;

            lock (Gate)
            {
                context = _context;

                if (context == null)
                    Pending.Enqueue(action);
            }

            if (context != null)
            {
                Schedule(context, action);
            }
            else
            {
                Initialize();
            }
        }

        private static void Schedule(
            SynchronizationContext context,
            Action action)
        {
            try
            {
                context.Post(_ =>
                {
                    try
                    {
                        action();
                    }
                    catch (Exception ex)
                    {
                        TestModLog.Write(
                            "MAIN THREAD TASK FAILED: " + ex
                        );

                        Debug.LogError(ex);
                    }
                }, null);
            }
            catch (Exception ex)
            {
                TestModLog.Write(
                    "Scheduling failed: " + ex
                );
            }
        }
    }

    public static class Bootstrap
    {
        public static void Init()
        {
            TestModLog.Write("========== INJECTION STARTED ==========");

            TestModLog.Write(
                "Worker thread: " +
                Thread.CurrentThread.ManagedThreadId
            );

            try
            {
                MainThreadDispatcher.Post(() =>
                {
                    TestModLog.Write(
                        "========== MAIN THREAD TASK STARTED =========="
                    );

                    TestModLog.Write(
                        "Unity thread: " +
                        Thread.CurrentThread.ManagedThreadId
                    );

                    try
                    {
                        TestModLog.Write(
                            "STEP 1: Creating GameObject"
                        );

                        GameObject host = new GameObject(
                            "TestMod_MainThreadTest"
                        );

                        TestModLog.Write(
                            "STEP 2: GameObject created successfully"
                        );

                        UnityEngine.Object.DontDestroyOnLoad(host);

                        TestModLog.Write(
                            "STEP 3: DontDestroyOnLoad succeeded"
                        );

                        Debug.Log(
                            "[TestMod] Main-thread GameObject created!"
                        );

                        TestModLog.Write(
                            "========== TEST SUCCESSFUL =========="
                        );
                    }
                    catch (Exception ex)
                    {
                        TestModLog.Write(
                            "GAMEOBJECT CREATION FAILED: " + ex
                        );

                        Debug.LogError(ex);
                    }
                });

                TestModLog.Write(
                    "Task submitted to dispatcher."
                );
            }
            catch (Exception ex)
            {
                TestModLog.Write(
                    "INJECTION INITIALIZATION FAILED: " + ex
                );

                throw;
            }
        }
    }
}
