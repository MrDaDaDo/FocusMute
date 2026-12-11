namespace FocusMute;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\FocusMute_SingleInstance", out bool created);
        if (!created)
        {
            MessageBox.Show("FocusMute 已經在執行中（請查看右下角系統匣）。", "FocusMute",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}
