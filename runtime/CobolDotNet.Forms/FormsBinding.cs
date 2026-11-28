// Windows forms from COBOL (design: FORMS.md).
//
// A form is a COBOL group; each control on it is a subordinate group named like the control;
// each property is an item named CONTROL-PROPERTY (FIRSTNAME-ENABLED, which the compiler also
// accepts as FirstName.Enabled). The items are bound to the controls' .NET properties by
// name, using the data description the compiler writes for the debugger, so any property of
// any control works, and a programmer can leave out the ones they don't need.
//
//   CALL "SP-FORM-SHOW"   USING form             create (the designer's form, or an empty one), show
//   CALL "SP-FORM-WAIT"   USING form             send changes, wait for an event, copy everything back
//   CALL "SP-FORM-UPDATE" USING form             send changes now (a progress bar in a long job)
//   CALL "SP-FORM-CLOSE"  USING form
//   CALL "SP-ADD-CONTROL" USING form control type   a new control, named and set up from its group
//
// The program runs on its own thread; every control is touched only on the UI thread (WinUi).

using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CobolDotNet.Runtime;

namespace CobolDotNet.Forms;

public static class FormsBinding
{
    sealed class Prop
    {
        public string Item;            // the COBOL name, e.g. FIRSTNAME-TEXT
        public object Target;          // Control, ToolStripItem or the Form
        public PropertyInfo Info;      // null for ITEMS / ITEMCOUNT
        public string Special;
        public CobField Field;         // ITEMS: the first entry
        public int Count;              // ITEMS: entries in the table
        public byte[] Snap;
    }

    sealed class FormState
    {
        public CobVar Var;
        public string Name;
        public Form Form;
        public readonly List<Prop> Props = new();
        public CobField EventField, SenderField;
        public readonly BlockingCollection<(string sender, string evt)> Events = new();
        public volatile bool Pushing, Closing;
        public bool Shown;
        public readonly Dictionary<object, string> Names = new(ReferenceEqualityComparer.Instance);
        public readonly HashSet<string> Bound = new(StringComparer.OrdinalIgnoreCase);
    }

    sealed class Key : IEquatable<Key>
    {
        readonly byte[] arr; readonly int off;
        public Key(CobField f) { arr = f.data.Arr; off = f.data.Off; }
        public bool Equals(Key k) => k != null && ReferenceEquals(arr, k.arr) && off == k.off;
        public override bool Equals(object o) => Equals(o as Key);
        public override int GetHashCode() => HashCode.Combine(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(arr), off);
    }

    static readonly Dictionary<Key, FormState> forms = new();
    static readonly HashSet<string> warned = new(StringComparer.OrdinalIgnoreCase);
    static ScriptPlayer script = ScriptPlayer.FromEnvironment();

    // ------------------------------------------------------------ the routines

    [CobolBuiltin("SP-FORM-SHOW")]
    public static int SP_FORM_SHOW()
    {
        var st = State("SP-FORM-SHOW", create: true);
        if (st == null) return DialogAnswer.BadCall;
        WinUi.Invoke(() =>
        {
            if (!st.Shown)
            {
                SyncFirstTime(st);
                Place(st.Form);
                st.Form.Show();
                st.Shown = true;
            }
            else
            {
                Push(st);
                st.Form.Activate();
            }
        });
        return DialogAnswer.Ok;
    }

    [CobolBuiltin("SP-FORM-WAIT")]
    public static int SP_FORM_WAIT()
    {
        var st = State("SP-FORM-WAIT", create: true);
        if (st == null) return DialogAnswer.BadCall;
        if (!st.Shown) SP_FORM_SHOW();
        WinUi.Invoke(() => Push(st));
        (string sender, string evt) e;
        while (!st.Events.TryTake(out e))
        {
            if (script != null)
            {
                if (!script.Step(st)) throw new CobRuntimeException("the forms test script (COB_FORMS_SCRIPT) ran out before the program stopped waiting");
                continue;
            }
            e = st.Events.Take();
            break;
        }
        WinUi.Invoke(() => Pull(st));
        if (st.EventField != null) Cob.SetFieldText(st.EventField, e.evt);
        if (st.SenderField != null) Cob.SetFieldText(st.SenderField, e.sender);
        return DialogAnswer.Ok;
    }

    [CobolBuiltin("SP-FORM-UPDATE")]
    public static int SP_FORM_UPDATE()
    {
        var st = State("SP-FORM-UPDATE", create: false);
        if (st == null) return DialogAnswer.BadCall;
        WinUi.Invoke(() => { Push(st); st.Form.Update(); });
        return DialogAnswer.Ok;
    }

    [CobolBuiltin("SP-FORM-CLOSE")]
    public static int SP_FORM_CLOSE()
    {
        var f = Cob.BuiltinArg(0);
        if (f == null) return Cob.BuiltinBadCall("SP-FORM-CLOSE", "the first argument, the form's group, is missing");
        if (!forms.TryGetValue(new Key(f), out var st)) return DialogAnswer.Ok;
        forms.Remove(new Key(f));
        WinUi.Invoke(() => { st.Closing = true; st.Form.Close(); st.Form.Dispose(); });
        return DialogAnswer.Ok;
    }

    [CobolBuiltin("SP-ADD-CONTROL")]
    public static int SP_ADD_CONTROL()
    {
        const string who = "SP-ADD-CONTROL";
        var st = State(who, create: true);
        if (st == null) return DialogAnswer.BadCall;
        var cf = Cob.BuiltinArg(1);
        var type = Cob.BuiltinArgText(2);
        if (cf == null) return Cob.BuiltinBadCall(who, "the second argument, the control's group, is missing");
        var cv = FindWithin(st.Var, cf);
        if (cv == null) return Cob.BuiltinBadCall(who, "the control's group must be inside the form's group, such as 05 FIRSTNAME under 01 FORM1");
        if (string.IsNullOrWhiteSpace(type)) type = TypeItem(cv);
        if (string.IsNullOrWhiteSpace(type)) return Cob.BuiltinBadCall(who, "the third argument, the kind of control (TextBox, Button ...), is missing");
        var t = ControlType(type);
        if (t == null) return Cob.BuiltinBadCall(who, $"there's no Windows control called {type.Trim()}");
        return WinUi.Invoke(() =>
        {
            var parent = ParentFor(st, cv);
            var c = (Control)Activator.CreateInstance(t);
            c.Name = NetName(GroupName(cv));
            parent.Controls.Add(c);
            BindControl(st, cv, c);
            // a new control: its group's values (blank ones keep the control's defaults)
            foreach (var p in st.Props.Where(p => ReferenceEquals(p.Target, c))) FirstSync(st, p);
            return DialogAnswer.Ok;
        });
    }

    // ------------------------------------------------------------ the form and its groups

    static FormState State(string who, bool create)
    {
        var f = Cob.BuiltinArg(0);
        if (f == null) return Fail(who, "the first argument, the form's group (such as FORM1), is missing");
        var key = new Key(f);
        if (forms.TryGetValue(key, out var st)) return st;
        if (!create) return Fail(who, "that form isn't open: CALL \"SP-FORM-SHOW\" first");
        var v = Cob.BuiltinFindVar(f);
        if (v == null || v.Children.Count == 0)
            return Fail(who, "the first argument must be the form's group, such as FORM1 (COPY FORM1 in WORKING-STORAGE)");
        st = new FormState { Var = v, Name = GroupName(v) };
        WinUi.Invoke(() => Build(st));
        forms[key] = st;
        return st;

        static FormState Fail(string who, string what) { Cob.BuiltinBadCall(who, what); return null; }
    }

    static void Build(FormState st)
    {
        st.Form = CreateForm(st.Name);
        st.Names[st.Form] = st.Name;
        Hook(st, st.Form);
        foreach (var c in st.Var.Children) BindItem(st, st.Var, c, st.Form);
    }

    static void BindItem(FormState st, CobVar owner, CobVar c, Control parent)
    {
        if (c.Children.Count > 0 && c.Occurs <= 1)
        {
            // a control's group: the designer's control, or one this group asks for (NAME-TYPE)
            var target = FindTarget(st.Form, GroupName(c));
            if (target == null && TypeItem(c) is string type && ControlType(type) is Type t)
            {
                var made = (Control)Activator.CreateInstance(t);
                made.Name = NetName(GroupName(c));
                parent.Controls.Add(made);
                target = made;
            }
            if (target != null) BindControl(st, c, target);
            return;
        }
        // an item of the form itself: FORM1-TEXT, and the event fields
        string prop = Suffix(c.Name, GroupName(owner));
        if (prop == null) return;
        if (prop == "EVENT") { st.EventField = c.Field; return; }
        if (prop == "SENDER") { st.SenderField = c.Field; return; }
        BindProp(st, st.Form, c, prop);
    }

    static void BindControl(FormState st, CobVar group, object target)
    {
        string name = GroupName(group);
        st.Names[target] = name;
        Hook(st, target);
        foreach (var c in group.Children)
        {
            if (c.Children.Count > 0 && c.Occurs <= 1)
            {
                // a control inside this one (a panel, group box or tab page holding others)
                BindItem(st, group, c, target as Control ?? st.Form);
                continue;
            }
            string prop = Suffix(c.Name, name);
            if (prop == null || prop == "TYPE") continue;
            BindProp(st, target, c, prop);
        }
    }

    static void BindProp(FormState st, object target, CobVar item, string prop)
    {
        if (!st.Bound.Add(item.Name)) return;
        var p = new Prop { Item = item.Name, Target = target, Field = item.Field };
        if (prop == "ITEMS" && item.Occurs > 1) { p.Special = "ITEMS"; p.Count = item.Occurs; }
        else if (prop == "ITEMCOUNT") p.Special = "ITEMCOUNT";
        else
        {
            p.Info = target.GetType().GetProperty(prop.Replace("-", ""),
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (p.Info == null || !p.Info.CanRead || p.Info.GetIndexParameters().Length > 0)
            {
                Warn($"{item.Name}: a {target.GetType().Name} has no property called {prop}");
                return;
            }
        }
        if ((p.Special != null) && target.GetType().GetProperty("Items")?.GetValue(target) is not IList)
        {
            Warn($"{item.Name}: a {target.GetType().Name} has no list of items");
            return;
        }
        st.Props.Add(p);
    }

    /// <summary>The COBOL group's own name without a -CTL ending (used when the name is a reserved word).</summary>
    static string GroupName(CobVar v)
    {
        var n = v.Name ?? "";
        int paren = n.IndexOf('(');
        if (paren > 0) n = n[..paren];
        return n.EndsWith("-CTL", StringComparison.OrdinalIgnoreCase) ? n[..^4] : n;
    }

    /// <summary>The property part of FIRSTNAME-ENABLED: ENABLED (null if it doesn't start with the control's name).</summary>
    static string Suffix(string item, string control)
    {
        if (item == null) return null;
        string pre = control + "-";
        return item.StartsWith(pre, StringComparison.OrdinalIgnoreCase) && item.Length > pre.Length
            ? item[pre.Length..].ToUpperInvariant() : null;
    }

    static string NetName(string cobol) => cobol.Replace('-', '_');

    static string Normal(string s) => (s ?? "").Replace("-", "").Replace("_", "").ToUpperInvariant();

    static string TypeItem(CobVar group)
    {
        string name = GroupName(group);
        foreach (var c in group.Children)
            if (Suffix(c.Name, name) == "TYPE" && c.Field != null) return Cob.FieldText(c.Field).Trim();
        return null;
    }

    static CobVar FindWithin(CobVar v, CobField f)
    {
        foreach (var c in v.Children)
        {
            if (c.Field != null && ReferenceEquals(c.Field.data.Arr, f.data.Arr) && c.Field.data.Off == f.data.Off
                && c.Field.size == f.size && c.Children.Count > 0)
                return c;
            var inner = FindWithin(c, f);
            if (inner != null) return inner;
        }
        return null;
    }

    static Control ParentFor(FormState st, CobVar control)
    {
        // the nearest enclosing group that is itself a control (a panel, group box, tab page)
        CobVar Walk(CobVar from, CobVar target, CobVar best)
        {
            foreach (var c in from.Children)
            {
                if (ReferenceEquals(c, target) || (c.Field != null && target.Field != null && c.Field.data.Off == target.Field.data.Off && c.Name == target.Name))
                    return best;
                if (c.Children.Count > 0)
                {
                    var isControl = FindTarget(st.Form, GroupName(c)) is Control;
                    var r = Walk(c, target, isControl ? c : best);
                    if (r != null) return r;
                }
            }
            return null;
        }
        var parentGroup = Walk(st.Var, control, null);
        return parentGroup != null && FindTarget(st.Form, GroupName(parentGroup)) is Control pc ? pc : st.Form;
    }

    static Form CreateForm(string cobolName)
    {
        string want = Normal(cobolName);
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (a == typeof(FormsBinding).Assembly || a.IsDynamic) continue;
            Type[] types;
            try { types = a.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
            foreach (var t in types)
                if (typeof(Form).IsAssignableFrom(t) && !t.IsAbstract && Normal(t.Name) == want && t.GetConstructor(Type.EmptyTypes) != null)
                    return (Form)Activator.CreateInstance(t);
        }
        return new CobolForm { Name = NetName(cobolName), Text = cobolName, ClientSize = new Size(640, 420) };
    }

    static Type ControlType(string name)
    {
        string want = Normal(name);
        foreach (var asm in new[] { typeof(Control).Assembly, typeof(FormsBinding).Assembly })
            foreach (var t in asm.GetExportedTypes())
                if (typeof(Control).IsAssignableFrom(t) && !t.IsAbstract && Normal(t.Name) == want && !typeof(Form).IsAssignableFrom(t))
                    return t;
        return null;
    }

    /// <summary>A control (or menu item) on the form by name; hyphens may be underscores.</summary>
    static object FindTarget(Form form, string cobolName)
    {
        string want = Normal(cobolName);
        object found = null;
        void Walk(Control.ControlCollection cs)
        {
            foreach (Control c in cs)
            {
                if (found != null) return;
                if (Normal(c.Name) == want) { found = c; return; }
                if (c is ToolStrip ts) WalkItems(ts.Items);
                Walk(c.Controls);
            }
        }
        void WalkItems(ToolStripItemCollection items)
        {
            foreach (ToolStripItem i in items)
            {
                if (found != null) return;
                if (Normal(i.Name) == want) { found = i; return; }
                if (i is ToolStripDropDownItem d) WalkItems(d.DropDownItems);
            }
        }
        Walk(form.Controls);
        return found;
    }

    // ------------------------------------------------------------ events

    static void Hook(FormState st, object target)
    {
        void Raise(string evt)
        {
            if (st.Pushing || st.Closing) return;
            st.Events.Add((st.Names.TryGetValue(target, out var n) ? n : "", evt));
        }
        switch (target)
        {
            case Form f:
                f.FormClosing += (s, e) =>
                {
                    if (st.Closing || e.CloseReason != CloseReason.UserClosing) return;
                    e.Cancel = true;                // the program decides (SP-FORM-CLOSE)
                    Raise("CLOSE");
                };
                break;
            case LinkLabel l: l.LinkClicked += (s, e) => Raise("CLICK"); break;
            case ButtonBase b: b.Click += (s, e) => Raise("CLICK"); break;
            case ListBox lb:
                lb.SelectedIndexChanged += (s, e) => Raise("CHANGE");
                lb.DoubleClick += (s, e) => Raise("DOUBLE-CLICK");
                break;
            case ComboBox cb: cb.SelectedIndexChanged += (s, e) => Raise("CHANGE"); break;
            case TextBoxBase tb:
                tb.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter && !(tb is TextBox t && t.Multiline && t.AcceptsReturn))
                    {
                        e.SuppressKeyPress = true;
                        Raise("ENTER");
                    }
                };
                break;
            case NumericUpDown n: n.ValueChanged += (s, e) => Raise("CHANGE"); break;
            case TrackBar tr: tr.ValueChanged += (s, e) => Raise("CHANGE"); break;
            case DateTimePicker dp: dp.ValueChanged += (s, e) => Raise("CHANGE"); break;
            case MonthCalendar mc: mc.DateSelected += (s, e) => Raise("CHANGE"); break;
            case TabControl tc: tc.SelectedIndexChanged += (s, e) => Raise("CHANGE"); break;
            case PictureBox pb: pb.Click += (s, e) => Raise("CLICK"); break;
            case ToolStripItem ti: ti.Click += (s, e) => Raise("CLICK"); break;
        }
    }

    // ------------------------------------------------------------ copying values

    /// <summary>The first time: a blank or zero item takes the control's (designer's) value; any other is sent.</summary>
    static void SyncFirstTime(FormState st)
    {
        foreach (var p in st.Props) FirstSync(st, p);
    }

    static void FirstSync(FormState st, Prop p)
    {
        if (IsBlank(p)) PullOne(p); else PushOne(st, p);
        p.Snap = Snapshot(p);
    }

    static bool IsBlank(Prop p)
    {
        if (p.Special == "ITEMS")
        {
            for (int i = 0; i < p.Count; i++) if (Cob.FieldText(Cob.FieldAt(p.Field, i)).Trim().Length > 0) return false;
            return true;
        }
        return Cob.IsNumericField(p.Field) ? Cob.FieldDecimal(p.Field) == 0 : Cob.FieldText(p.Field).Trim().Length == 0;
    }

    static byte[] Snapshot(Prop p)
    {
        if (p.Special != "ITEMS") return Cob.FieldBytes(p.Field);
        var all = new List<byte>();
        for (int i = 0; i < p.Count; i++) all.AddRange(Cob.FieldBytes(Cob.FieldAt(p.Field, i)));
        return all.ToArray();
    }

    static void Push(FormState st)
    {
        st.Pushing = true;
        try
        {
            // the item count goes with the items: push ITEMS when either changed
            var changed = st.Props.Where(p => !Snapshot(p).AsSpan().SequenceEqual(p.Snap ?? Array.Empty<byte>())).ToList();
            foreach (var p in st.Props)
                if (p.Special == "ITEMS" && !changed.Contains(p)
                    && changed.Any(q => q.Special == "ITEMCOUNT" && ReferenceEquals(q.Target, p.Target)))
                    changed.Add(p);
            foreach (var p in changed) { PushOne(st, p); p.Snap = Snapshot(p); }
        }
        finally { st.Pushing = false; }
    }

    static void Pull(FormState st)
    {
        foreach (var p in st.Props) { PullOne(p); p.Snap = Snapshot(p); }
    }

    static void PullOne(Prop p)
    {
        try
        {
            if (p.Special == "ITEMS")
            {
                var items = (IList)p.Target.GetType().GetProperty("Items").GetValue(p.Target);
                for (int i = 0; i < p.Count; i++)
                    Cob.SetFieldText(Cob.FieldAt(p.Field, i), i < items.Count ? Convert.ToString(items[i], CultureInfo.InvariantCulture) : "");
                return;
            }
            if (p.Special == "ITEMCOUNT")
            {
                var items = (IList)p.Target.GetType().GetProperty("Items").GetValue(p.Target);
                Cob.SetFieldDecimal(p.Field, items.Count);
                return;
            }
            ToCobol(p.Info.GetValue(p.Target), p.Field);
        }
        catch (Exception e) { Warn($"{p.Item}: {Inner(e).Message}"); }
    }

    static void PushOne(FormState st, Prop p)
    {
        try
        {
            if (p.Special == "ITEMCOUNT") return;      // sent with the items
            if (p.Special == "ITEMS")
            {
                var items = (IList)p.Target.GetType().GetProperty("Items").GetValue(p.Target);
                var countProp = st.Props.FirstOrDefault(q => q.Special == "ITEMCOUNT" && ReferenceEquals(q.Target, p.Target));
                int n;
                if (countProp != null) n = (int)Math.Clamp(Cob.FieldDecimal(countProp.Field), 0, p.Count);
                else { n = p.Count; while (n > 0 && Cob.FieldText(Cob.FieldAt(p.Field, n - 1)).Trim().Length == 0) n--; }
                items.Clear();
                for (int i = 0; i < n; i++) items.Add(Cob.FieldText(Cob.FieldAt(p.Field, i)).TrimEnd());
                return;
            }
            if (!p.Info.CanWrite) return;
            if (FromCobol(p.Field, p.Info.PropertyType, out var value)) p.Info.SetValue(p.Target, value);
        }
        catch (Exception e) { Warn($"{p.Item}: {Inner(e).Message}"); }
    }

    static Exception Inner(Exception e) => e is TargetInvocationException t && t.InnerException != null ? t.InnerException : e;

    // the COBOL colors 0-7, as FOREGROUND-COLOR numbers them
    static readonly Color[] CobolColors =
    {
        Color.FromArgb(0, 0, 0), Color.FromArgb(0, 0, 170), Color.FromArgb(0, 170, 0), Color.FromArgb(0, 170, 170),
        Color.FromArgb(170, 0, 0), Color.FromArgb(170, 0, 170), Color.FromArgb(170, 85, 0), Color.FromArgb(170, 170, 170),
    };

    static void ToCobol(object v, CobField f)
    {
        bool num = Cob.IsNumericField(f);
        switch (v)
        {
            case null: Cob.SetFieldText(f, num ? "0" : ""); return;
            case string s: Cob.SetFieldText(f, s); return;
            case bool b: if (num) Cob.SetFieldDecimal(f, b ? 1 : 0); else Cob.SetFieldText(f, b ? "Y" : "N"); return;
            case DateTime d:
                if (num && f.size >= 14) Cob.SetFieldDecimal(f, decimal.Parse(d.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture));
                else if (num) Cob.SetFieldDecimal(f, decimal.Parse(d.ToString("yyyyMMdd", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture));
                else Cob.SetFieldText(f, d.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                return;
            case Color c:
                if (num)
                {
                    int best = 0; double bd = double.MaxValue;
                    for (int i = 0; i < 8; i++)
                    {
                        double dd = Math.Pow(c.R - CobolColors[i].R, 2) + Math.Pow(c.G - CobolColors[i].G, 2) + Math.Pow(c.B - CobolColors[i].B, 2);
                        if (dd < bd) { bd = dd; best = i; }
                    }
                    Cob.SetFieldDecimal(f, best);
                }
                else Cob.SetFieldText(f, c.IsNamedColor ? c.Name : $"#{c.R:X2}{c.G:X2}{c.B:X2}");
                return;
            case Enum e: if (num) Cob.SetFieldDecimal(f, Convert.ToInt64(e, CultureInfo.InvariantCulture)); else Cob.SetFieldText(f, e.ToString()); return;
            case byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal:
                Cob.SetFieldDecimal(f, Convert.ToDecimal(v, CultureInfo.InvariantCulture)); return;
            default:
                var conv = TypeDescriptor.GetConverter(v);
                Cob.SetFieldText(f, conv.CanConvertTo(typeof(string)) ? conv.ConvertToInvariantString(v) : v.ToString());
                return;
        }
    }

    static bool FromCobol(CobField f, Type t, out object value)
    {
        value = null;
        bool num = Cob.IsNumericField(f);
        string text = Cob.FieldText(f);
        var u = Nullable.GetUnderlyingType(t) ?? t;
        if (u == typeof(string) || u == typeof(object)) { value = text.TrimEnd(); return true; }
        if (u == typeof(bool))
        {
            value = num ? Cob.FieldDecimal(f) != 0 : text.Trim().Length > 0 && "YT1".Contains(char.ToUpperInvariant(text.Trim()[0]));
            return true;
        }
        if (u == typeof(DateTime))
        {
            var digits = num ? Cob.FieldDecimal(f).ToString("0", CultureInfo.InvariantCulture) : text.Trim();
            if (DateTime.TryParseExact(digits, new[] { "yyyyMMddHHmmss", "yyyyMMdd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            { value = d; return true; }
            return false;
        }
        if (u == typeof(Color))
        {
            if (num) { value = CobolColors[(int)Math.Clamp(Cob.FieldDecimal(f), 0, 7)]; return true; }
            var s = text.Trim();
            if (s.StartsWith('#') && s.Length == 7 && int.TryParse(s[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgb))
            { value = Color.FromArgb((rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); return true; }
            var named = Color.FromName(s);
            if (named.IsKnownColor) { value = named; return true; }
            return false;
        }
        if (u.IsEnum)
        {
            if (num) { value = Enum.ToObject(u, (long)Cob.FieldDecimal(f)); return true; }
            if (Enum.TryParse(u, text.Trim().Replace(" ", ""), true, out var ev)) { value = ev; return true; }
            return false;
        }
        if (u.IsPrimitive || u == typeof(decimal))
        {
            value = Convert.ChangeType(Cob.FieldDecimal(f), u, CultureInfo.InvariantCulture);
            return true;
        }
        var conv = TypeDescriptor.GetConverter(u);
        if (conv.CanConvertFrom(typeof(string)) && text.Trim().Length > 0)
        {
            value = conv.ConvertFromInvariantString(text.Trim());
            return true;
        }
        return false;
    }

    static void Warn(string what)
    {
        if (!warned.Add(what)) return;
        Console.Error.WriteLine("libcob: warning: " + what);
    }

    // ------------------------------------------------------------ placing windows

    static void Place(Form f)
    {
        if (script == null) return;
        // under the test script, keep test windows out of the way: off the screen
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new Point(-4000, -4000);
        f.ShowInTaskbar = false;
    }

    // ------------------------------------------------------------ test script

    /// <summary>
    /// COB_FORMS_SCRIPT=file: what a user does, one line at a time, played whenever the program
    /// waits (SP-FORM-WAIT) and nothing has happened yet:
    ///   SET name.Property value     type or choose something (Text, Checked, SelectedIndex ...)
    ///   CLICK name                  click a button, check box, link, menu item or picture
    ///   ENTER name                  press Enter in a text box
    ///   CLOSE                       close the form with its X
    /// </summary>
    sealed class ScriptPlayer
    {
        readonly Queue<string> lines;
        ScriptPlayer(IEnumerable<string> l) => lines = new Queue<string>(l);

        public static ScriptPlayer FromEnvironment()
        {
            var f = Environment.GetEnvironmentVariable("COB_FORMS_SCRIPT");
            if (string.IsNullOrEmpty(f) || !File.Exists(f)) return null;
            return new ScriptPlayer(File.ReadAllLines(f).Select(x => x.Trim()).Where(x => x.Length > 0 && !x.StartsWith('#')));
        }

        public bool Step(FormState st)
        {
            if (lines.Count == 0) return false;
            var line = lines.Dequeue();
            Console.Out.Flush();
            WinUi.Invoke(() => Play(st, line));
            return true;
        }

        static void Play(FormState st, string line)
        {
            var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
            string verb = parts[0].ToUpperInvariant();
            object Target(string n) => FindTarget(st.Form, n)
                ?? (Normal(n) == Normal(st.Form.Name) ? st.Form : null)
                ?? throw new CobRuntimeException($"forms script: no control named {n}");
            switch (verb)
            {
                case "SET":
                {
                    var dot = parts[1].LastIndexOf('.');
                    var t = Target(parts[1][..dot]);
                    var pi = t.GetType().GetProperty(parts[1][(dot + 1)..], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                    string val = parts.Length > 2 ? parts[2] : "";
                    var u = pi.PropertyType;
                    object v = u == typeof(string) ? val
                        : u == typeof(bool) ? "YT1".Contains(char.ToUpperInvariant(val.FirstOrDefault()))
                        : u == typeof(DateTime) ? DateTime.ParseExact(val, "yyyyMMdd", CultureInfo.InvariantCulture)
                        : TypeDescriptor.GetConverter(u).ConvertFromInvariantString(val);
                    pi.SetValue(t, v);
                    break;
                }
                case "CLICK":
                    switch (Target(parts[1]))
                    {
                        case LinkLabel l: typeof(LinkLabel).GetMethod("OnLinkClicked", BindingFlags.NonPublic | BindingFlags.Instance)
                            .Invoke(l, new object[] { new LinkLabelLinkClickedEventArgs(l.Links.Count > 0 ? l.Links[0] : null) }); break;
                        case IButtonControl b: b.PerformClick(); break;
                        case ToolStripItem i: i.PerformClick(); break;
                        case Control c: typeof(Control).GetMethod("OnClick", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(c, new object[] { EventArgs.Empty }); break;
                    }
                    break;
                case "ENTER":
                    if (Target(parts[1]) is Control ec)
                        typeof(Control).GetMethod("OnKeyDown", BindingFlags.NonPublic | BindingFlags.Instance)
                            .Invoke(ec, new object[] { new KeyEventArgs(Keys.Enter) });
                    break;
                case "CLOSE":
                    st.Form.Close();
                    break;
                case "EXPECT":
                {
                    // EXPECT name.Property value: prints PASS or FAIL (for testing a Windows program)
                    var dot = parts[1].LastIndexOf('.');
                    var t = Target(parts[1][..dot]);
                    var pi = t.GetType().GetProperty(parts[1][(dot + 1)..], BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                    string want = parts.Length > 2 ? parts[2] : "";
                    string got = Convert.ToString(pi.GetValue(t), CultureInfo.InvariantCulture);
                    Console.Out.WriteLine((got == want ? "PASS  " : "FAIL  ") + parts[1] + " = [" + got + "]" + (got == want ? "" : " wanted [" + want + "]"));
                    Console.Out.Flush();
                    break;
                }
                default:
                    throw new CobRuntimeException($"forms script: don't know \"{line}\"");
            }
        }
    }
}
