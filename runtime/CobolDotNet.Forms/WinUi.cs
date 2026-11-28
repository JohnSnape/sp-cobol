// The one Windows UI thread of a COBOL program: forms (SP-FORM-SHOW), dialogs and the
// DOS-style text window all live on it, so they can own each other. The COBOL program runs
// on its own thread and hands work to this one with Invoke.

using System;
using System.Threading;
using System.Windows.Forms;

namespace CobolDotNet.Forms;

public static class WinUi
{
    static Control marshal;
    static readonly object gate = new();

    static void Start()
    {
        if (marshal != null) return;
        lock (gate)
        {
            if (marshal != null) return;
            var ready = new ManualResetEventSlim();
            Control made = null;
            var t = new Thread(() =>
            {
                try { Application.EnableVisualStyles(); } catch (InvalidOperationException) { }
                try { Application.SetCompatibleTextRenderingDefault(false); } catch (InvalidOperationException) { }
                try { Application.SetHighDpiMode(HighDpiMode.SystemAware); } catch (InvalidOperationException) { }
                made = new Control();
                _ = made.Handle;          // the window that receives Invoke calls
                ready.Set();
                Application.Run();        // the message loop; it ends with the process
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Name = "COBOL Windows UI";
            t.Start();
            ready.Wait();
            marshal = made;
        }
    }

    /// <summary>Run f on the UI thread and wait for its result.</summary>
    public static T Invoke<T>(Func<T> f)
    {
        Start();
        if (!marshal.InvokeRequired) return f();
        return (T)marshal.Invoke(f);
    }

    public static void Invoke(Action a) => Invoke(() => { a(); return 0; });

    /// <summary>Run a on the UI thread without waiting.</summary>
    public static void Post(Action a)
    {
        Start();
        marshal.BeginInvoke(a);
    }

    public static bool OnUiThread => marshal != null && !marshal.InvokeRequired;
}
