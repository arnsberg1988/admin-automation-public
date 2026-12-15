using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Admin Automation")]
[assembly: System.Reflection.AssemblyProduct("Admin Automation")]
[assembly: System.Reflection.AssemblyCopyright("Copyright © 2026 Eugen Beidel")]
[assembly: System.Reflection.AssemblyVersion("0.1.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace AdminAutomation
{
    static class Program
    {
        const string Title = "Admin Automation";

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
                {
                    if (!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
                    {
                        if (args.Length != 0)
                            throw new InvalidOperationException("Administrator rights are required.");
                        using (Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--admin")
                        {
                            UseShellExecute = true,
                            Verb = "runas",
                            WorkingDirectory = Environment.SystemDirectory
                        })) { }
                        return 0;
                    }
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new AdminWindow());
                return 0;
            }
            catch (Win32Exception error)
            {
                if (error.NativeErrorCode == 1223) return 1;
                ShowError(error);
            }
            catch (Exception error) { ShowError(error); }
            return 1;
        }

        static void ShowError(Exception error)
        {
            MessageBox.Show("Could not continue.\n\n"
                + error.Message, Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
