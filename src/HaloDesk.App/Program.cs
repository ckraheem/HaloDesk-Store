namespace HaloDesk.App;

/// <summary>Process entry point.</summary>
internal static class Program
{
    /// <summary>Starts HaloDesk.</summary>
    [STAThread]
    public static void Main()
    {
        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
