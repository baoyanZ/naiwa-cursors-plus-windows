using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyProduct("奶蛙光标")]
[assembly: AssemblyTitle("奶蛙光标")]
[assembly: AssemblyVersion("1.7.0.0")]

internal static class Program
{
	[STAThread]
	private static void Main(string[] args)
	{
		bool createdNew;
		using (new Mutex(initiallyOwned: true, "Local\\NaiwaCursorApp", out createdNew))
		{
			if (!createdNew)
			{
				return;
			}
			try
			{
				CursorTheme cursorTheme = new CursorTheme(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NaiwaCursorSize"));
				if (args.Length == 1 && args[0] == "--startup")
				{
					if (cursorTheme.StartsAtLogin && cursorTheme.IsPersisted)
					{
						cursorTheme.Apply(cursorTheme.Percent);
					}
				}
				else
				{
					Application.EnableVisualStyles();
					Application.SetCompatibleTextRenderingDefault(defaultValue: false);
					Application.Run(new SettingsWindow(cursorTheme));
				}
			}
			catch (Exception ex)
			{
				Environment.ExitCode = 1;
				if (args.Length == 0)
				{
					MessageBox.Show(ex.Message, "奶蛙光标", MessageBoxButtons.OK, MessageBoxIcon.Hand);
				}
			}
		}
	}
}
