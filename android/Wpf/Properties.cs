using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace System.Windows
{
    [Flags] public enum FrameworkPropertyMetadataOptions { None = 0, AffectsMeasure = 1, AffectsArrange = 2, AffectsParentMeasure = 4, AffectsParentArrange = 8, AffectsRender = 16, Inherits = 32, BindsTwoWayByDefault = 256 }
    public delegate void PropertyChangedCallback(DependencyObject d, DependencyPropertyChangedEventArgs e);
    public delegate object CoerceValueCallback(DependencyObject d, object baseValue);
    public delegate bool ValidateValueCallback(object value);
    public delegate void DependencyPropertyChangedEventHandler(object sender, DependencyPropertyChangedEventArgs e);
    public readonly struct DependencyPropertyChangedEventArgs(DependencyProperty p, object? was, object? now)
    {
        public DependencyProperty Property => p; public object? OldValue => was; public object? NewValue => now;
    }
    public class PropertyMetadata
    {
        public PropertyMetadata() { }
        public PropertyMetadata(object? def) { DefaultValue = def; HasDefault = true; }
        public PropertyMetadata(PropertyChangedCallback cb) { PropertyChangedCallback = cb; }
        public PropertyMetadata(object? def, PropertyChangedCallback? cb) : this(def) { PropertyChangedCallback = cb; }
        public PropertyMetadata(object? def, PropertyChangedCallback? cb, CoerceValueCallback? co) : this(def, cb) { CoerceValueCallback = co; }
        public object? DefaultValue { get; set; } internal bool HasDefault;
        public PropertyChangedCallback? PropertyChangedCallback { get; set; }
        public CoerceValueCallback? CoerceValueCallback { get; set; }
    }
    public class FrameworkPropertyMetadata : PropertyMetadata
    {
        internal FrameworkPropertyMetadataOptions Options;
        public FrameworkPropertyMetadata() { }
        public FrameworkPropertyMetadata(object? def) : base(def) { }
        public FrameworkPropertyMetadata(PropertyChangedCallback cb) : base(cb) { }
        public FrameworkPropertyMetadata(object? def, PropertyChangedCallback cb) : base(def, cb) { }
        public FrameworkPropertyMetadata(object? def, FrameworkPropertyMetadataOptions o) : base(def) { Options = o; }
        public FrameworkPropertyMetadata(object? def, FrameworkPropertyMetadataOptions o, PropertyChangedCallback? cb) : base(def, cb) { Options = o; }
        public FrameworkPropertyMetadata(object? def, FrameworkPropertyMetadataOptions o, PropertyChangedCallback? cb, CoerceValueCallback? co) : base(def, cb, co) { Options = o; }
        public FrameworkPropertyMetadata(object? def, PropertyChangedCallback cb, CoerceValueCallback co) : base(def, cb, co) { }
        public bool BindsTwoWayByDefault { get => Options.HasFlag(FrameworkPropertyMetadataOptions.BindsTwoWayByDefault); set => Options |= FrameworkPropertyMetadataOptions.BindsTwoWayByDefault; }
    }
    public sealed class DependencyPropertyKey { public DependencyProperty DependencyProperty { get; internal set; } }
    public sealed class DependencyProperty
    {
        public static readonly object UnsetValue = new Unset();
        private sealed class Unset { public override string ToString() => "{DependencyProperty.UnsetValue}"; }
        private static readonly Dictionary<(string, Type), DependencyProperty> Known = [];
        public string Name { get; private set; } public Type PropertyType { get; private set; } public Type OwnerType { get; private set; }
        public PropertyMetadata DefaultMetadata { get; private set; }
        internal bool Inherits; internal FrameworkPropertyMetadataOptions Options;
        private Dictionary<Type, PropertyMetadata>? _by; private readonly Dictionary<Type, PropertyMetadata> _cache = [];
        public static DependencyProperty Register(string name, Type type, Type owner) => Register(name, type, owner, null);
        public static DependencyProperty Register(string name, Type type, Type owner, PropertyMetadata? m) => Register(name, type, owner, m, null);
        public static DependencyProperty Register(string name, Type type, Type owner, PropertyMetadata? m, ValidateValueCallback? v)
        {
            m ??= new PropertyMetadata();
            if (!m.HasDefault) { m.DefaultValue = type.IsValueType ? Activator.CreateInstance(type) : null; m.HasDefault = true; }
            var p = new DependencyProperty { Name = name, PropertyType = type, OwnerType = owner, DefaultMetadata = m };
            if (m is FrameworkPropertyMetadata f) { p.Options = f.Options; p.Inherits = f.Options.HasFlag(FrameworkPropertyMetadataOptions.Inherits); }
            lock (Known) Known[(name, owner)] = p;
            return p;
        }
        public static DependencyProperty RegisterAttached(string name, Type type, Type owner) => Register(name, type, owner, null);
        public static DependencyProperty RegisterAttached(string name, Type type, Type owner, PropertyMetadata m) => Register(name, type, owner, m);
        public static DependencyPropertyKey RegisterReadOnly(string name, Type type, Type owner, PropertyMetadata m) => new() { DependencyProperty = Register(name, type, owner, m) };
        public DependencyProperty AddOwner(Type owner) { lock (Known) Known[(Name, owner)] = this; return this; }
        public DependencyProperty AddOwner(Type owner, PropertyMetadata m) { AddOwner(owner); OverrideMetadata(owner, m); return this; }
        public void OverrideMetadata(Type t, PropertyMetadata m)
        {
            if (!m.HasDefault) { m.DefaultValue = DefaultMetadata.DefaultValue; m.HasDefault = true; }
            m.PropertyChangedCallback ??= DefaultMetadata.PropertyChangedCallback;
            m.CoerceValueCallback ??= DefaultMetadata.CoerceValueCallback;
            lock (_cache) { (_by ??= [])[t] = m; _cache.Clear(); }
        }
        public PropertyMetadata GetMetadata(Type t)
        {
            if (_by == null) return DefaultMetadata;
            lock (_cache)
            {
                if (_cache.TryGetValue(t, out var m)) return m;
                for (var at = t; at != null; at = at.BaseType) if (_by.TryGetValue(at, out m)) return _cache[t] = m;
                return _cache[t] = DefaultMetadata;
            }
        }
        internal static DependencyProperty? Find(Type t, string name)
        {
            for (var at = t; at != null; at = at.BaseType)
            {
                System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(at.TypeHandle);
                lock (Known) if (Known.TryGetValue((name, at), out var p)) return p;
            }
            return null;
        }
        public override string ToString() => Name;
    }

    public class DependencyObject : DispatcherObject
    {
        private Dictionary<DependencyProperty, object?>? _local, _style, _anim;
        internal Dictionary<DependencyProperty, BindingExpression>? Bindings;
        private Dictionary<DependencyProperty, EventHandler?>? _watch;

        internal virtual DependencyObject? InheritanceParent => null;

        public object GetValue(DependencyProperty p)
        {
            if (_anim != null && _anim.TryGetValue(p, out var v)) return v!;
            if (_local != null && _local.TryGetValue(p, out v)) return v!;
            if (_style != null && _style.TryGetValue(p, out v)) return v!;
            if (p.Inherits)
                for (var up = InheritanceParent; up != null; up = up.InheritanceParent)
                {
                    if (up._anim != null && up._anim.TryGetValue(p, out v)) return v!;
                    if (up._local != null && up._local.TryGetValue(p, out v)) return v!;
                    if (up._style != null && up._style.TryGetValue(p, out v)) return v!;
                }
            return p.GetMetadata(GetType()).DefaultValue!;
        }
        internal bool HasOwn(DependencyProperty p) => (_local?.ContainsKey(p) ?? false) || (_style?.ContainsKey(p) ?? false) || (_anim?.ContainsKey(p) ?? false);
        public object ReadLocalValue(DependencyProperty p) => _local != null && _local.TryGetValue(p, out var v) ? v! : DependencyProperty.UnsetValue;

        public void SetValue(DependencyProperty p, object? value)
        {
            if (value == DependencyProperty.UnsetValue) { ClearValue(p); return; }
            if (value is BindingBase b) { BindingOperations.SetBinding(this, p, b); return; }
            if (value != null && p.PropertyType == typeof(double) && value is int i) value = (double)i;
            var co = p.GetMetadata(GetType()).CoerceValueCallback;
            if (co != null) { value = co(this, value!); if (value == DependencyProperty.UnsetValue) return; }
            var was = GetValue(p);
            (_local ??= [])[p] = value;
            Raise(p, was);
            if (Bindings != null && Bindings.TryGetValue(p, out var e)) e.TargetChanged();
        }
        public void SetValue(DependencyPropertyKey k, object? value) => SetValue(k.DependencyProperty, value);
        public void SetCurrentValue(DependencyProperty p, object? value) => SetValue(p, value);
        public void ClearValue(DependencyProperty p)
        {
            Bindings?.Remove(p);
            if (_local == null || !_local.ContainsKey(p)) return;
            var was = GetValue(p); _local.Remove(p); Raise(p, was);
        }
        public void CoerceValue(DependencyProperty p) { if (_local != null && _local.TryGetValue(p, out var v)) SetValue(p, v); }
        public void InvalidateProperty(DependencyProperty p) { }
        internal void SetStyleValue(DependencyProperty p, object? value) { var was = GetValue(p); (_style ??= [])[p] = value; Raise(p, was); }
        internal void ClearStyleValue(DependencyProperty p) { if (_style == null || !_style.ContainsKey(p)) return; var was = GetValue(p); _style.Remove(p); Raise(p, was); }
        internal object? BaseValue(DependencyProperty p)
        {
            if (_anim == null || !_anim.Remove(p, out var a)) return GetValue(p);
            var v = GetValue(p); _anim[p] = a; return v;
        }
        internal void SetAnimated(DependencyProperty p, object? value) { var was = GetValue(p); (_anim ??= [])[p] = value; Raise(p, was); }
        internal void ClearAnimated(DependencyProperty p) { if (_anim == null || !_anim.ContainsKey(p)) return; var was = GetValue(p); _anim.Remove(p); Raise(p, was); }

        private void Raise(DependencyProperty p, object? was)
        {
            var now = GetValue(p);
            if (Equals(was, now)) return;
            var e = new DependencyPropertyChangedEventArgs(p, was, now);
            OnPropertyChanged(e);
        }
        protected virtual void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            e.Property.GetMetadata(GetType()).PropertyChangedCallback?.Invoke(this, e);
            if (_watch != null && _watch.TryGetValue(e.Property, out var h)) h?.Invoke(this, EventArgs.Empty);
        }
        internal void Watch(DependencyProperty p, EventHandler h) { _watch ??= []; _watch.TryGetValue(p, out var was); _watch[p] = was + h; }
        internal void Unwatch(DependencyProperty p, EventHandler h) { if (_watch != null && _watch.TryGetValue(p, out var was)) _watch[p] = was - h; }
    }

    internal interface IFreezableUser { void OnFreezableChanged(Freezable f); }

    public abstract class Freezable : DependencyObject, IFreezableUser
    {
        private List<WeakReference<IFreezableUser>>? _users;
        public bool IsFrozen { get; private set; } public bool CanFreeze => true;
        public void Freeze() => IsFrozen = true;
        public event EventHandler? Changed;
        internal void Use(IFreezableUser user)
        {
            if (IsFrozen) return;
            _users ??= [];
            for (int i = _users.Count - 1; i >= 0; i--)
                if (!_users[i].TryGetTarget(out var u)) _users.RemoveAt(i); else if (ReferenceEquals(u, user)) return;
            _users.Add(new(user));
        }
        internal void Unuse(IFreezableUser user) => _users?.RemoveAll(w => !w.TryGetTarget(out var u) || ReferenceEquals(u, user));
        internal void Touch()
        {
            Changed?.Invoke(this, EventArgs.Empty);
            if (_users == null) return;
            foreach (var w in _users.ToArray()) if (w.TryGetTarget(out var u)) u.OnFreezableChanged(this);
        }
        void IFreezableUser.OnFreezableChanged(Freezable f) => Touch();
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            (e.OldValue as Freezable)?.Unuse(this); (e.NewValue as Freezable)?.Use(this);
            Touch();
        }
        public Freezable Clone() { var c = (Freezable)MemberwiseClone(); c.IsFrozen = false; c._users = null; return c; }
        public Freezable CloneCurrentValue() => Clone();
        public Freezable GetAsFrozen() { Freeze(); return this; }
    }

    /// <summary>담긴 것이 바뀌면 주인에게 알리는 목록.</summary>
    public class FreezableCollection<T> : Freezable, IList<T>, IList
    {
        private readonly List<T> _items = [];
        public T this[int i] { get => _items[i]; set { _items[i] = value; Touch(); } }
        public int Count => _items.Count; public bool IsReadOnly => false;
        public void Add(T v) { _items.Add(v); (v as Freezable)?.Use(this); Touch(); }
        public void Clear() { _items.Clear(); Touch(); }
        public bool Contains(T v) => _items.Contains(v); public void CopyTo(T[] a, int i) => _items.CopyTo(a, i);
        public int IndexOf(T v) => _items.IndexOf(v);
        public void Insert(int i, T v) { _items.Insert(i, v); (v as Freezable)?.Use(this); Touch(); }
        public bool Remove(T v) { bool r = _items.Remove(v); Touch(); return r; }
        public void RemoveAt(int i) { _items.RemoveAt(i); Touch(); }
        public List<T>.Enumerator GetEnumerator() => _items.GetEnumerator();
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => _items.GetEnumerator(); IEnumerator IEnumerable.GetEnumerator() => _items.GetEnumerator();
        bool IList.IsFixedSize => false; bool ICollection.IsSynchronized => false; object ICollection.SyncRoot => this;
        object? IList.this[int i] { get => _items[i]; set => this[i] = (T)value!; }
        int IList.Add(object? v) { Add((T)v!); return Count - 1; } bool IList.Contains(object? v) => v is T t && Contains(t); int IList.IndexOf(object? v) => v is T t ? IndexOf(t) : -1;
        void IList.Insert(int i, object? v) => Insert(i, (T)v!); void IList.Remove(object? v) { if (v is T t) Remove(t); } void ICollection.CopyTo(Array a, int i) => ((IList)_items).CopyTo(a, i);
    }
}

namespace System.ComponentModel
{
    using System.Windows;
    public sealed class DependencyPropertyDescriptor
    {
        private DependencyProperty _p;
        public DependencyProperty DependencyProperty => _p;
        public static DependencyPropertyDescriptor FromProperty(DependencyProperty p, Type t) => new() { _p = p };
        public void AddValueChanged(object o, EventHandler h) => ((DependencyObject)o).Watch(_p, h);
        public void RemoveValueChanged(object o, EventHandler h) => ((DependencyObject)o).Unwatch(_p, h);
    }
    public struct SortDescription(string name, ListSortDirection dir) { public string PropertyName { get; set; } = name; public ListSortDirection Direction { get; set; } = dir; }
    public class SortDescriptionCollection : ObservableCollection<SortDescription> { }
    public interface ICollectionView : IEnumerable
    {
        Predicate<object>? Filter { get; set; } SortDescriptionCollection SortDescriptions { get; } ObservableCollection<GroupDescription> GroupDescriptions { get; } void Refresh(); IEnumerable SourceCollection { get; }
    }
    public abstract class GroupDescription { }
}

namespace System.Windows.Data
{
    public enum BindingMode { TwoWay, OneWay, OneTime, OneWayToSource, Default }
    public enum UpdateSourceTrigger { Default, PropertyChanged, LostFocus, Explicit }
    public interface IValueConverter { object Convert(object value, Type targetType, object parameter, CultureInfo culture); object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture); }
    public class RelativeSource { public static RelativeSource TemplatedParent { get; } = new(); public static RelativeSource Self { get; } = new(); }
    public abstract class BindingBase { public string? StringFormat { get; set; } public object? FallbackValue { get; set; } = DependencyProperty.UnsetValue; public object? TargetNullValue { get; set; } = DependencyProperty.UnsetValue; }
    public class PropertyPath(string path) { public string Path => path; public static implicit operator PropertyPath(string s) => new(s); }
    public class Binding : BindingBase
    {
        public static readonly object DoNothing = new();
        public Binding() { } public Binding(string path) { Path = new(path); }
        public PropertyPath? Path { get; set; } public object? Source { get; set; } public RelativeSource? RelativeSource { get; set; } public string? ElementName { get; set; }
        public IValueConverter? Converter { get; set; } public object? ConverterParameter { get; set; } public CultureInfo? ConverterCulture { get; set; }
        internal Binding Copy(BindingMode m) => new() { Path = Path, Source = Source, RelativeSource = RelativeSource, Converter = Converter, ConverterParameter = ConverterParameter, ConverterCulture = ConverterCulture, StringFormat = StringFormat, Mode = m, UpdateSourceTrigger = UpdateSourceTrigger };
        public BindingMode Mode { get; set; } = BindingMode.Default; public UpdateSourceTrigger UpdateSourceTrigger { get; set; }
    }
    public abstract class BindingExpressionBase { public virtual void UpdateTarget() { } public virtual void UpdateSource() { } }
    public sealed class BindingExpression : BindingExpressionBase
    {
        private readonly DependencyObject _target; private readonly DependencyProperty _p; private readonly Binding _b; private object? _source; private bool _busy;
        public Binding ParentBinding => _b; public object? DataItem => _source;
        internal DependencyObject? Templated;
        internal BindingExpression(DependencyObject t, DependencyProperty p, Binding b) { _target = t; _p = p; _b = b; }
        internal void Attach()
        {
            var next = _b.Source ?? (_b.RelativeSource == RelativeSource.TemplatedParent ? (object?)Templated ?? (_target as FrameworkElement)?.TemplatedParent
                       : _b.RelativeSource == RelativeSource.Self ? _target : (_target as FrameworkElement)?.DataContext);
            if (!ReferenceEquals(next, _source))
            {
                if (_source is INotifyPropertyChanged was) was.PropertyChanged -= OnSource;
                _source = next;
                if (_b.Mode != BindingMode.OneTime)
                {
                    if (_source is INotifyPropertyChanged now) now.PropertyChanged += OnSource;
                    else if (_source is DependencyObject d && _b.Path is { } path && DependencyProperty.Find(d.GetType(), path.Path.Split('.')[0]) is { } dp) d.Watch(dp, (_, _) => UpdateTarget());
                }
            }
            UpdateTarget();
        }
        private void OnSource(object? s, PropertyChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(e.PropertyName) || _b.Path == null || _b.Path.Path.StartsWith(e.PropertyName)) UpdateTarget();
        }
        internal static object? Read(object? o, string? path)
        {
            if (string.IsNullOrEmpty(path) || path == ".") return o;
            foreach (var part in path.Split('.'))
            {
                if (o == null) return null;
                string name = part; string? index = null;
                int at = part.IndexOf('['); if (at >= 0) { index = part[(at + 1)..].TrimEnd(']'); name = part[..at]; }
                if (name.Length > 0)
                {
                    var pi = o.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
                    if (pi == null) return DependencyProperty.UnsetValue;
                    o = pi.GetValue(o);
                }
                if (index != null) o = o switch { IList l when int.TryParse(index, out int n) => n < l.Count ? l[n] : null, IDictionary d => d[index], _ => null };
            }
            return o;
        }
        internal static void Write(object? o, string? path, object? v)
        {
            if (o == null || string.IsNullOrEmpty(path)) return;
            int cut = path.LastIndexOf('.'); if (cut >= 0) { o = Read(o, path[..cut]); path = path[(cut + 1)..]; }
            var pi = o?.GetType().GetProperty(path, BindingFlags.Instance | BindingFlags.Public);
            if (pi == null || !pi.CanWrite) return;
            pi.SetValue(o, To(v, pi.PropertyType));
        }
        internal static object? To(object? v, Type t)
        {
            if (v == null || t.IsInstanceOfType(v)) return v;
            var u = Nullable.GetUnderlyingType(t);
            if (u != null) { if (v is string { Length: 0 }) return null; t = u; if (t.IsInstanceOfType(v)) return v; }
            if (t == typeof(string)) return System.Convert.ToString(v, CultureInfo.CurrentCulture);
            if (t.IsEnum) return v is string s ? Enum.Parse(t, s) : Enum.ToObject(t, v);
            if (t == typeof(ImageSource) && v is string uri) return new Media.Imaging.BitmapImage(new Uri(uri));
            if (typeof(Brush).IsAssignableFrom(t) && v is string c) return new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
            return System.Convert.ChangeType(v, t, CultureInfo.CurrentCulture);
        }
        public override void UpdateTarget()
        {
            if (_busy) return; _busy = true;
            try
            {
                object? v = _source == null ? DependencyProperty.UnsetValue : Read(_source, _b.Path?.Path);
                if (v != DependencyProperty.UnsetValue)
                {
                    if (_b.Converter != null) v = _b.Converter.Convert(v!, _p.PropertyType, _b.ConverterParameter!, _b.ConverterCulture ?? CultureInfo.CurrentCulture);
                    if (v == Binding.DoNothing) return;
                    if (_b.StringFormat != null && v != DependencyProperty.UnsetValue) v = _b.StringFormat.Contains('{') ? string.Format(CultureInfo.CurrentCulture, _b.StringFormat, v) : string.Format(CultureInfo.CurrentCulture, $"{{0:{_b.StringFormat}}}", v);
                }
                if (v == DependencyProperty.UnsetValue) v = _b.FallbackValue;
                if (v == null && _b.TargetNullValue != DependencyProperty.UnsetValue) v = _b.TargetNullValue;
                if (v == DependencyProperty.UnsetValue) v = _p.GetMetadata(_target.GetType()).DefaultValue;
                _target.SetValue(_p, _p.PropertyType == typeof(object) ? v : To(v, _p.PropertyType));
            }
            catch (Exception ex) { Diagnostics.Debug.WriteLine($"[Binding] {_b.Path?.Path}: {ex.Message}"); }
            finally { _busy = false; }
        }
        private bool TwoWay => _b.Mode == BindingMode.TwoWay || _b.Mode == BindingMode.OneWayToSource || _b.Mode == BindingMode.Default && _p.GetMetadata(_target.GetType()) is FrameworkPropertyMetadata { BindsTwoWayByDefault: true };
        internal void TargetChanged() { if (!_busy && TwoWay && _b.UpdateSourceTrigger != UpdateSourceTrigger.Explicit) UpdateSource(); }
        public override void UpdateSource()
        {
            if (_source == null || !TwoWay) return;
            _busy = true;
            try
            {
                object? v = _target.GetValue(_p);
                if (_b.Converter != null) v = _b.Converter.ConvertBack(v!, typeof(object), _b.ConverterParameter!, CultureInfo.CurrentCulture);
                if (v != Binding.DoNothing) Write(_source, _b.Path?.Path, v);
            }
            catch (Exception ex) { Diagnostics.Debug.WriteLine($"[Binding] 되적기 {_b.Path?.Path}: {ex.Message}"); }
            finally { _busy = false; }
        }
    }
    public static class BindingOperations
    {
        public static BindingExpression? GetBindingExpression(DependencyObject d, DependencyProperty p) => d.Bindings != null && d.Bindings.TryGetValue(p, out var e) ? e : null;
        public static BindingExpressionBase SetBinding(DependencyObject d, DependencyProperty p, BindingBase b) => SetBinding(d, p, b, null);
        internal static BindingExpressionBase SetBinding(DependencyObject d, DependencyProperty p, BindingBase b, DependencyObject? templated)
        {
            var e = new BindingExpression(d, p, (Binding)b) { Templated = templated };
            (d.Bindings ??= [])[p] = e; e.Attach(); return e;
        }
        public static void ClearBinding(DependencyObject d, DependencyProperty p) => d.ClearValue(p);
    }
    public class PropertyGroupDescription(string name) : GroupDescription { public string PropertyName => name; }
    /// <summary>목록을 거르고 줄 세워 내보이는 것 — ItemsControl.Items 의 바탕이기도 하다.</summary>
    public class CollectionView : ICollectionView, INotifyPropertyChanged
    {
        internal IEnumerable? Source; internal List<object?> View = []; internal Action? ViewChanged;
        private Predicate<object>? _filter;
        internal CollectionView() { SortDescriptions.CollectionChanged += (_, _) => Refresh(); }
        public CollectionView(IEnumerable source) : this() { Source = source; Refresh(); }
        public Predicate<object>? Filter { get => _filter; set { _filter = value; Refresh(); } }
        public SortDescriptionCollection SortDescriptions { get; } = [];
        public ObservableCollection<GroupDescription> GroupDescriptions { get; } = [];
        public IEnumerable SourceCollection => Source ?? View;
        public event PropertyChangedEventHandler? PropertyChanged;
        public virtual int Count => View.Count; public bool IsEmpty => Count == 0;
        public bool Contains(object? o) => View.Contains(o); public int IndexOf(object? o) => View.IndexOf(o);
        public IEnumerator GetEnumerator() => View.GetEnumerator();
        public virtual void Refresh()
        {
            if (Source != null)
            {
                IEnumerable<object?> list = Source.Cast<object?>();
                if (_filter != null) list = list.Where(o => _filter(o!));
                IOrderedEnumerable<object?>? sorted = null;
                foreach (var s in SortDescriptions)
                {
                    object? Key(object? o) => BindingExpression.Read(o, s.PropertyName);
                    sorted = s.Direction == ListSortDirection.Ascending
                        ? sorted == null ? list.OrderBy(Key, Comparer) : sorted.ThenBy(Key, Comparer)
                        : sorted == null ? list.OrderByDescending(Key, Comparer) : sorted.ThenByDescending(Key, Comparer);
                }
                View = (sorted ?? list).ToList();
            }
            ViewChanged?.Invoke();
        }
        private static readonly Comparer<object?> Comparer = Comparer<object?>.Create((a, b) =>
        {
            if (a == null || b == null) return a == b ? 0 : a == null ? -1 : 1;
            if (a is string s && b is string t) return string.Compare(s, t, StringComparison.CurrentCulture);
            return a is IComparable c && a.GetType() == b.GetType() ? c.CompareTo(b) : string.Compare(a.ToString(), b.ToString(), StringComparison.CurrentCulture);
        });
    }
    public class ListCollectionView(IList list) : CollectionView(list) { }
    public class CollectionViewSource
    {
        private static readonly Runtime.CompilerServices.ConditionalWeakTable<object, CollectionView> Views = [];
        public static ICollectionView GetDefaultView(object source) => Views.GetValue(source, s => new CollectionView((IEnumerable)s));
    }
}
