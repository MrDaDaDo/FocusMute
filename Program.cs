namespace FocusMute;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\FocusMute_SingleInstance", out bool created);
        if (!created)
        {
            MessageBox.Show(Strings.AlreadyRunning, "FocusMute",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}
