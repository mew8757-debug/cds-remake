using System.Diagnostics;
using CdsDroid;

namespace System.Windows.Threading
{
    public enum DispatcherPriority { Invalid = -1, Inactive, SystemIdle, ApplicationIdle, ContextIdle, Background, Input, Loaded, Render, DataBind, Normal, Send }
    public enum DispatcherOperationStatus { Pending, Aborted, Completed, Executing }

    public class DispatcherFrame
    {
        public DispatcherFrame() { }
        public DispatcherFrame(bool exitWhenRequested) { }
        private volatile bool _continue = true;
        public bool Continue { get => _continue; set { _continue = value; if (!value) Dispatcher.WakeAll(); } }
    }

    public class DispatcherOperation
    {
        internal Dispatcher Owner; internal Delegate Body; internal object?[]? Args;
        internal readonly TaskCompletionSource Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Exception? Error;
        internal bool Rethrow;
        public DispatcherPriority Priority { get; internal set; }
        public DispatcherOperationStatus Status { get; internal set; }
        public object? Result { get; internal set; }
        public Task Task => Done.Task;
        public event EventHandler? Completed;
        public Dispatcher Dispatcher => Owner;
        public System.Runtime.CompilerServices.TaskAwaiter GetAwaiter() => Done.Task.GetAwaiter();
        public bool Abort() { if (Status != DispatcherOperationStatus.Pending) return false; Status = DispatcherOperationStatus.Aborted; Done.TrySetCanceled(); return true; }
        public DispatcherOperationStatus Wait() { if (Status is DispatcherOperationStatus.Pending) Owner.WaitFor(this); return Status; }
        internal void Run()
        {
            if (Status != DispatcherOperationStatus.Pending) return;
            Status = DispatcherOperationStatus.Executing;
            try
            {
                Result = Body switch
                {
                    Action a => Call(a),
                    _ => Body.DynamicInvoke(Args),
                };
                Status = DispatcherOperationStatus.Completed;
                Done.TrySetResult();
                Completed?.Invoke(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                if (ex is System.Reflection.TargetInvocationException { InnerException: { } inner }) ex = inner;
                Status = DispatcherOperationStatus.Completed;
                Error = ex;
                Done.TrySetResult();
                if (!Rethrow) Owner.Report(ex);
            }
        }
        private static object? Call(Action a) { a(); return null; }
    }

    public class DispatcherUnhandledExceptionEventArgs(Dispatcher d, Exception ex) : EventArgs
    {
        public Exception Exception => ex; public bool Handled { get; set; } public Dispatcher Dispatcher => d;
    }
    public delegate void DispatcherUnhandledExceptionEventHandler(object sender, DispatcherUnhandledExceptionEventArgs e);

    public class DispatcherObject
    {
        private readonly Dispatcher _dispatcher = Dispatcher.ForObject();
        public Dispatcher Dispatcher => _dispatcher;
        public bool CheckAccess() => _dispatcher.CheckAccess();
        public void VerifyAccess() { }
    }

    public sealed class Dispatcher
    {
        [ThreadStatic] private static Dispatcher? _current;
        private static readonly List<Dispatcher> All = [];
        /// <summary>게임 화면을 돌리는 스레드의 것. 그 스레드만 화면을 그린다.</summary>
        public static Dispatcher? Main { get; internal set; }
        public static Dispatcher CurrentDispatcher => _current ??= Create();
        public Thread Thread { get; } = Thread.CurrentThread;
        internal static Dispatcher ForObject() => _current ?? Main ?? CurrentDispatcher;

        private readonly object _gate = new();
        private readonly Queue<DispatcherOperation>[] _queues = Enumerable.Range(0, 11).Select(_ => new Queue<DispatcherOperation>()).ToArray();
        private readonly AutoResetEvent _wake = new(false);
        private readonly List<DispatcherTimer> _timers = [];
        private readonly Stack<DispatcherFrame> _frames = new();
        public bool HasShutdownStarted { get; private set; }
        public bool HasShutdownFinished { get; private set; }
        public event EventHandler? ShutdownStarted, ShutdownFinished;
        public event DispatcherUnhandledExceptionEventHandler? UnhandledException;

        private static Dispatcher Create() { var d = new Dispatcher(); lock (All) All.Add(d); return d; }
        internal static void WakeAll() { lock (All) foreach (var d in All) d._wake.Set(); }
        public static Dispatcher? FromThread(Thread t) { lock (All) return All.FirstOrDefault(d => d.Thread == t); }
        public bool CheckAccess() => Thread.CurrentThread == Thread;
        public void VerifyAccess() { }

        private DispatcherOperation Post(DispatcherPriority p, Delegate body, object?[]? args)
        {
            var op = new DispatcherOperation { Owner = this, Body = body, Args = args, Priority = p };
            lock (_gate) _queues[(int)p].Enqueue(op);
            _wake.Set();
            return op;
        }
        public DispatcherOperation BeginInvoke(Delegate m, params object?[]? args) => Post(DispatcherPriority.Normal, m, args);
        public DispatcherOperation BeginInvoke(Delegate m, DispatcherPriority p, params object?[]? args) => Post(p, m, args);
        public DispatcherOperation BeginInvoke(DispatcherPriority p, Delegate m) => Post(p, m, null);
        public DispatcherOperation BeginInvoke(DispatcherPriority p, Delegate m, object? arg) => Post(p, m, [arg]);
        public DispatcherOperation InvokeAsync(Action a, DispatcherPriority p = DispatcherPriority.Normal) => Post(p, a, null);
        public DispatcherOperation InvokeAsync<T>(Func<T> f, DispatcherPriority p = DispatcherPriority.Normal) => Post(p, f, null);
        public void Invoke(Action a) => Invoke(a, DispatcherPriority.Send);
        public void Invoke(Action a, DispatcherPriority p)
        {
            if (p == DispatcherPriority.Send && CheckAccess()) { a(); return; }
            var op = Post(p, a, null); op.Rethrow = true;
            WaitFor(op);
            if (op.Error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(op.Error);
        }
        public T Invoke<T>(Func<T> f)
        {
            T result = default!;
            Invoke(() => { result = f(); });
            return result;
        }
        public object? Invoke(Delegate m, params object?[]? args) => Invoke(() => m.DynamicInvoke(args));
        public object? Invoke(DispatcherPriority p, Delegate m) { object? r = null; Invoke(() => { r = m.DynamicInvoke(); }, p); return r; }

        internal void WaitFor(DispatcherOperation op)
        {
            if (!CheckAccess()) { op.Done.Task.Wait(); return; }
            var frame = new DispatcherFrame();
            op.Done.Task.ContinueWith(_ => { frame.Continue = false; _wake.Set(); }, TaskContinuationOptions.ExecuteSynchronously);
            PushFrame(frame);
        }

        internal void Report(Exception ex)
        {
            var e = new DispatcherUnhandledExceptionEventArgs(this, ex);
            Debug.WriteLine(ex);
            CdsDroid.Platform.Log("[오류] " + ex);
            try { UnhandledException?.Invoke(this, e); if (this == Main) Application.Current?.RaiseUnhandled(e); }
            catch (Exception again) { CdsDroid.Platform.Log("[오류 처리 중 오류] " + again); }
        }

        internal void AddTimer(DispatcherTimer t) { lock (_gate) if (!_timers.Contains(t)) _timers.Add(t); _wake.Set(); }
        internal void RemoveTimer(DispatcherTimer t) { lock (_gate) _timers.Remove(t); }

        public static void Run() => PushFrame(new DispatcherFrame());
        public static void PushFrame(DispatcherFrame frame) { var was = CdsDroid.Screen.Nest(); try { CurrentDispatcher.Loop(frame); } finally { CdsDroid.Screen.Unnest(was); } }
        public static void ExitAllFrames() { foreach (var f in CurrentDispatcher._frames) f.Continue = false; }

        private void Loop(DispatcherFrame frame)
        {
            var was = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(this));
            _frames.Push(frame);
            try
            {
                while (frame.Continue && !HasShutdownStarted) Step();
            }
            finally
            {
                _frames.Pop();
                SynchronizationContext.SetSynchronizationContext(was);
                if (_frames.Count == 0 && HasShutdownStarted && !HasShutdownFinished) { HasShutdownFinished = true; ShutdownFinished?.Invoke(this, EventArgs.Empty); }
            }
        }

        private void Step()
        {
            double wait = Tick();
            if (this == Main)
            {
                try { wait = Math.Min(wait, CdsDroid.Screen.Frame()); }
                catch (Exception ex) { Report(ex); }
            }
            DispatcherOperation? op = null;
            lock (_gate)
                for (int p = 10; p >= 1; p--)
                    if (_queues[p].Count > 0) { op = _queues[p].Dequeue(); break; }
            if (op != null)
            {
                if (this == Main && op.Priority < DispatcherPriority.Render)
                {
                    try { CdsDroid.Screen.Layout(); } catch (Exception ex) { Report(ex); }
                }
                op.Run();
                return;
            }
            if (wait > 0) _wake.WaitOne(TimeSpan.FromMilliseconds(Math.Clamp(wait, 0.2, 250)));
        }

        /// <summary>때가 된 타이머를 줄에 세우고, 다음 타이머까지 남은 밀리초를 낸다.</summary>
        private double Tick()
        {
            long now = Stopwatch.GetTimestamp();
            double next = 250;
            lock (_gate)
                foreach (var t in _timers)
                {
                    double left = (t.Due - now) * 1000.0 / Stopwatch.Frequency;
                    if (t.Queued) continue;
                    if (left <= 0) { t.Queued = true; _queues[(int)t.Priority].Enqueue(new DispatcherOperation { Owner = this, Priority = t.Priority, Body = (Action)t.Fire }); }
                    else next = Math.Min(next, left);
                }
            return next;
        }

        public void InvokeShutdown()
        {
            if (!CheckAccess()) { Post(DispatcherPriority.Send, InvokeShutdown, null); return; }
            if (HasShutdownStarted) return;
            HasShutdownStarted = true;
            ShutdownStarted?.Invoke(this, EventArgs.Empty);
            _wake.Set();
        }
        public void BeginInvokeShutdown(DispatcherPriority p) => Post(p, InvokeShutdown, null);
    }

    public sealed class DispatcherSynchronizationContext(Dispatcher d) : SynchronizationContext
    {
        public override void Post(SendOrPostCallback cb, object? state) => d.BeginInvoke(DispatcherPriority.Normal, () => cb(state));
        public override void Send(SendOrPostCallback cb, object? state) => d.Invoke(() => cb(state));
        public override SynchronizationContext CreateCopy() => new DispatcherSynchronizationContext(d);
    }

    public class DispatcherTimer
    {
        private readonly Dispatcher _d;
        internal DispatcherPriority Priority; internal long Due; internal bool Queued;
        private TimeSpan _interval; private bool _on;
        public DispatcherTimer() : this(DispatcherPriority.Background) { }
        public DispatcherTimer(DispatcherPriority p) : this(p, Dispatcher.CurrentDispatcher) { }
        public DispatcherTimer(DispatcherPriority p, Dispatcher d) { _d = d; Priority = p; }
        public DispatcherTimer(TimeSpan every, DispatcherPriority p, EventHandler tick, Dispatcher d) : this(p, d) { _interval = every; Tick += tick; Start(); }
        public event EventHandler? Tick;
        public object? Tag { get; set; }
        public Dispatcher Dispatcher => _d;
        public TimeSpan Interval { get => _interval; set { _interval = value; if (_on) { Arm(); _d.AddTimer(this); } } }
        public bool IsEnabled { get => _on; set { if (value) Start(); else Stop(); } }
        private void Arm() => Due = Stopwatch.GetTimestamp() + (long)(_interval.TotalSeconds * Stopwatch.Frequency);
        public void Start() { if (_on) return; _on = true; Queued = false; Arm(); _d.AddTimer(this); }
        public void Stop() { _on = false; _d.RemoveTimer(this); }
        internal void Fire()
        {
            if (!_on) { Queued = false; return; }
            Arm(); Queued = false;
            Tick?.Invoke(this, EventArgs.Empty);
        }
    }
}
