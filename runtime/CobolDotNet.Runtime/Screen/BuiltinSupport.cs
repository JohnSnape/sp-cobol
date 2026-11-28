// What built-in routines in other assemblies (CobolDotNet.Forms: SP-FORM-SHOW ...) need from
// the runtime: the CALL's arguments, the COBOL data description of an argument (the names the
// compiler writes for the debugger), and reading / writing a field's value.

using System;
using System.Globalization;
using System.Numerics;
using static CobolDotNet.Runtime.CobConst;

namespace CobolDotNet.Runtime;

public static partial class Cob
{
    /// <summary>Argument i of the CALL being run (0-based), or null if it wasn't passed.</summary>
    public static CobField BuiltinArg(int i) => Arg(i);

    /// <summary>The argument as text (trailing spaces trimmed), or null.</summary>
    public static string BuiltinArgText(int i) => ArgText(i);

    /// <summary>A warning about a bad CALL; returns RETURN-CODE 9.</summary>
    public static int BuiltinBadCall(string who, string what) => BadCall(who, what);

    /// <summary>The COBOL data item (name, subordinate items) whose storage is this field.</summary>
    public static CobVar BuiltinFindVar(CobField f) => FindCobVar(f);

    public static bool IsNumericField(CobField f) => IsNumericItem(f);

    /// <summary>A field's value as text: numbers in DISPLAY form without leading zeros' sign games.</summary>
    public static string FieldText(CobField f)
    {
        if (!IsNumericItem(f)) return Latin1(f.Span).TrimEnd();
        return FieldDecimal(f).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Text into a field: PIC X space-padded (cut if too long), numbers parsed.</summary>
    public static void SetFieldText(CobField f, string s)
    {
        s ??= "";
        if (!IsNumericItem(f)) { PutText(f, s); return; }
        if (decimal.TryParse(s.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var d)) SetFieldDecimal(f, d);
    }

    public static decimal FieldDecimal(CobField f)
    {
        if (!IsNumericItem(f))
            return decimal.TryParse(Latin1(f.Span).Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var t) ? t : 0;
        var (v, s) = Num.Get(f);
        if (s < 0) { v *= Num.Pow10(-s); s = 0; }
        return (decimal)v / (decimal)Math.Pow(10, Math.Min(s, 28));
    }

    public static void SetFieldDecimal(CobField f, decimal d)
    {
        if (!IsNumericItem(f)) { PutText(f, d.ToString(CultureInfo.InvariantCulture)); return; }
        int scale = Math.Max(0, Math.Min(28, f.attr.scale));
        var scaled = decimal.Round(d * (decimal)Math.Pow(10, scale), 0, MidpointRounding.ToZero);
        Num.Store(f, new BigInteger(scaled), scale, 0);
    }

    /// <summary>The field's bytes (to notice what the program changed since last time).</summary>
    public static byte[] FieldBytes(CobField f) => f.Span.ToArray();

    /// <summary>A field for part of a COBOL item: occurrence n (0-based) of a table entry.</summary>
    public static CobField FieldAt(CobField first, int n) => new(first.size, first.data + n * first.size, first.attr);

    /// <summary>Routines CALL finds by name, from another assembly (CobolDotNet.Forms).</summary>
    public static void RegisterBuiltins(Type t) => AddBuiltins(t);
}

public sealed partial class CobVar
{
    // for built-in routines that walk a COBOL group (SP-FORM-SHOW); the debugger shows the proxy
    [System.Diagnostics.DebuggerBrowsable(System.Diagnostics.DebuggerBrowsableState.Never)]
    public CobField Field => fld;
    [System.Diagnostics.DebuggerBrowsable(System.Diagnostics.DebuggerBrowsableState.Never)]
    public System.Collections.Generic.IReadOnlyList<CobVar> Children => children;
    [System.Diagnostics.DebuggerBrowsable(System.Diagnostics.DebuggerBrowsableState.Never)]
    public int Occurs => occurs;
    [System.Diagnostics.DebuggerBrowsable(System.Diagnostics.DebuggerBrowsableState.Never)]
    public long Stride => stride;
}
