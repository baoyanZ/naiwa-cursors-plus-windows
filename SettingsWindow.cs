using System;
using System.Drawing;
using System.Windows.Forms;

internal sealed class SettingsWindow : Form
{
	private readonly CheckBox useTheme = new CheckBox
	{
		Text = "使用奶蛙光标",
		AutoSize = true
	};

	private readonly CheckBox startup = new CheckBox
	{
		Text = "登录时自动使用奶蛙",
		AutoSize = true
	};

	private readonly ComboBox size = new ComboBox
	{
		DropDownStyle = ComboBoxStyle.DropDownList,
		Width = 120
	};

	private readonly Button resize = new Button
	{
		Text = "应用大小",
		AutoSize = true
	};

	private readonly Label status = new Label
	{
		AutoSize = true
	};

	private bool updating;

	internal SettingsWindow(CursorTheme theme)
	{
		
		Text = "奶蛙光标";
		Font = new Font("Microsoft YaHei UI", 11f);
		base.AutoScaleMode = AutoScaleMode.Font;
		base.ClientSize = new Size(440, 245);
		base.FormBorderStyle = FormBorderStyle.FixedDialog;
		base.MaximizeBox = false;
		base.StartPosition = FormStartPosition.CenterScreen;
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Fill,
			FlowDirection = FlowDirection.TopDown,
			WrapContents = false,
			Padding = new Padding(16, 12, 16, 12)
		};
		FlowLayoutPanel settings = new FlowLayoutPanel
		{
			AutoSize = true
		};
		settings.Controls.Add(new Label
		{
			Text = "指针大小",
			AutoSize = true,
			Margin = new Padding(0, 5, 8, 0)
		});
		settings.Controls.Add(size);
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			AutoSize = true
		};
		Button button = new Button
		{
			Text = "恢复原指针",
			AutoSize = true
		};
		flowLayoutPanel2.Controls.Add(resize);
		flowLayoutPanel2.Controls.Add(button);
		flowLayoutPanel.Controls.Add(useTheme);
		flowLayoutPanel.Controls.Add(settings);
		flowLayoutPanel.Controls.Add(flowLayoutPanel2);
		flowLayoutPanel.Controls.Add(startup);
		flowLayoutPanel.Controls.Add(new Label
		{
			Text = "关闭自动使用后，本次登录仍可用奶蛙。",
			AutoSize = true
		});
		flowLayoutPanel.Controls.Add(status);
		base.Controls.Add(flowLayoutPanel);
		base.AcceptButton = resize;
		size.Items.AddRange(new object[6] { "迷你", "极小", "小", "中", "大", "最大" });
		size.SelectedIndex = Array.IndexOf(CursorTheme.Presets, theme.Percent);
		Func<int> selectedPercent = () => CursorTheme.Presets[size.SelectedIndex];
		
		Action refresh = delegate
		{
			updating = true;
			try
			{
				useTheme.Checked = theme.IsActive;
				startup.Checked = theme.StartsAtLogin;
				settings.Enabled = useTheme.Checked;
				resize.Enabled = useTheme.Checked;
			}
			finally
			{
				updating = false;
			}
		};
		useTheme.CheckedChanged += delegate
		{
			if (!updating)
			{
				Run(delegate
				{
					if (useTheme.Checked)
					{
						theme.Apply(selectedPercent());
					}
					else
					{
						theme.UseWindowsDefault();
					}
					status.Text = (useTheme.Checked ? "已切换到奶蛙" : "已切换到 Windows 默认指针");
				}, refresh);
			}
		};
		startup.CheckedChanged += delegate
		{
			if (!updating)
			{
				Run(delegate
				{
					theme.SetStartup(startup.Checked, selectedPercent());
					status.Text = (startup.Checked ? "已开启登录时自动使用" : "下次登录将使用 Windows 默认指针");
				}, refresh);
			}
		};
		resize.Click += delegate
		{
			Run(delegate
			{
				theme.Apply(selectedPercent());
				status.Text = string.Concat("已应用「", size.SelectedItem, "」");
			}, refresh);
		};
		button.Click += delegate
		{
			Run(delegate
			{
				status.Text = (theme.Restore() ? "已恢复原指针" : "暂无可恢复的指针设置");
			}, refresh);
		};
		refresh();
	}

	private void Run(Action action, Action refresh)
	{
		try
		{
			action();
		}
		catch (Exception ex)
		{
			MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Hand);
		}
		finally
		{
			refresh();
		}
	}
}
