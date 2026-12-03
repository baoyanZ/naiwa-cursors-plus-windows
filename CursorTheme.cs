using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class CursorTheme
{
	private sealed class Role
	{
		internal readonly string Name;

		internal readonly string Resource;

		internal readonly uint Id;

		internal Role(string name, string resource, uint id)
		{
			Name = name;
			Resource = resource;
			Id = id;
		}
	}

	public sealed class Setting
	{
		public string Name { get; set; }

		public string Kind { get; set; }

		public object Value { get; set; }
	}

	private const int Canvas = 96;

	private const string CursorKey = "Control Panel\\Cursors";

	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string StartupName = "NaiwaCursor";

	private const string SchemePrefix = "NaiwaCursors";

	internal static readonly int[] Presets = new int[6] { 15, 25, 40, 55, 70, 100 };

	private static readonly int[] ImageSizes = new int[7] { 32, 48, 64, 96, 128, 192, 256 };

	private static readonly Role[] Roles = new Role[17]
	{
		new Role("Arrow", "normal_select", 32512u),
		new Role("Help", "help_select", 0u),
		new Role("AppStarting", "working_in_background", 32650u),
		new Role("Wait", "busy", 32514u),
		new Role("Crosshair", "precision_select", 32515u),
		new Role("IBeam", "text_select", 32513u),
		new Role("NWPen", "handwriting", 0u),
		new Role("No", "unavailable", 32648u),
		new Role("SizeNS", "vertical_resize", 32645u),
		new Role("SizeWE", "horizontal_resize", 32644u),
		new Role("SizeNWSE", "diagonal_resize_nwse", 32642u),
		new Role("SizeNESW", "diagonal_resize_nesw", 32643u),
		new Role("SizeAll", "move", 32646u),
		new Role("UpArrow", "alternate_select", 32516u),
		new Role("Hand", "link_select", 32649u),
		new Role("Pin", "location_select", 0u),
		new Role("Person", "person_select", 0u)
	};

	private static readonly HashSet<string> Names = SettingNames();

	private readonly string directory;

	private readonly string backup;

	private readonly string sizeFile;

	private readonly string legacyPixelFile;

	private readonly string sessionFile;

	private readonly JavaScriptSerializer json = new JavaScriptSerializer();

	private static string StartupCommand => "\"" + Application.ExecutablePath + "\" --startup";

	internal bool StartsAtLogin
	{
		get
		{
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
			{
				return registryKey != null && string.Equals(registryKey.GetValue("NaiwaCursor") as string, StartupCommand, StringComparison.OrdinalIgnoreCase);
			}
		}
	}

	internal bool IsPersisted
	{
		get
		{
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\Cursors"))
			{
				return registryKey != null && IsThemeName(registryKey.GetValue("") as string);
			}
		}
	}

	internal bool IsActive
	{
		get
		{
			if (!IsPersisted)
			{
				if (File.Exists(sessionFile))
				{
					return File.ReadAllText(sessionFile) == LogonId();
				}
				return false;
			}
			return true;
		}
	}

	internal int Percent
	{
		get
		{
			int value;
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\Cursors"))
			{
				string text = ((registryKey == null) ? null : (registryKey.GetValue("") as string));
				if (IsThemeName(text) && text.EndsWith("%", StringComparison.Ordinal) && ParsePercent(text.Substring("NaiwaCursors".Length).Trim().TrimEnd('%'), out value))
				{
					return ClosestPreset(value);
				}
				if (IsThemeName(text) && text.EndsWith("px", StringComparison.OrdinalIgnoreCase) && int.TryParse(text.Substring("NaiwaCursors".Length, text.Length - "NaiwaCursors".Length - 2).Trim(), out value))
				{
					return ClosestPreset((double)value * 100.0 / 96.0);
				}
			}
			if (File.Exists(sizeFile) && ParsePercent(File.ReadAllText(sizeFile), out value))
			{
				return ClosestPreset(value);
			}
			if (File.Exists(legacyPixelFile) && int.TryParse(File.ReadAllText(legacyPixelFile), out value))
			{
				return ClosestPreset((double)value * 100.0 / 96.0);
			}
			string path = Path.Combine(directory, "last-size.txt");
			if (!File.Exists(path) || !ParsePercent(File.ReadAllText(path), out value))
			{
				return 40;
			}
			return ClosestPreset(value);
		}
	}

	internal CursorTheme(string directory)
	{
		this.directory = directory;
		backup = Path.Combine(directory, "previous-cursors.json");
		sizeFile = Path.Combine(directory, "last-visual-size.txt");
		legacyPixelFile = Path.Combine(directory, "last-pixel-size.txt");
		sessionFile = Path.Combine(directory, "current-session.txt");
	}

	private static int ClosestPreset(double percent)
	{
		int num = Presets[0];
		int[] presets = Presets;
		foreach (int num2 in presets)
		{
			if (Math.Abs((double)num2 - percent) < Math.Abs((double)num - percent))
			{
				num = num2;
			}
		}
		return num;
	}

	private static bool IsThemeName(string name)
	{
		if (!(name == "NaiwaCursors"))
		{
			return name?.StartsWith("NaiwaCursors ", StringComparison.Ordinal) ?? false;
		}
		return true;
	}

	private static bool ParsePercent(string text, out int value)
	{
		if (int.TryParse(text, out value) && value >= Presets[0])
		{
			return value <= 100;
		}
		return false;
	}

	internal void SetStartup(bool enabled, int percent)
	{
		if (enabled)
		{
			using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
			{
				registryKey.SetValue("NaiwaCursor", StartupCommand, RegistryValueKind.String);
			}
			try
			{
				Apply(percent);
				return;
			}
			catch
			{
				RemoveStartup();
				throw;
			}
		}
		if (IsActive)
		{
			ApplyTheme(percent, persist: false);
		}
		RemoveStartup();
	}

	private static void RemoveStartup()
	{
		using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run", writable: true))
		{
			registryKey?.DeleteValue("NaiwaCursor", throwOnMissingValue: false);
		}
	}

	internal void Apply(int percent)
	{
		ApplyTheme(percent, StartsAtLogin);
	}

    private const int MiniArtworkPixels = 10;

    private static int ArtworkSize(int side, int percent)
    {
        double ratio = percent == Presets[0] ? (double)MiniArtworkPixels / Canvas : percent / 100.0;
        return Math.Max(1, (int)Math.Round(side * ratio));
    }

    private string CursorCacheDirectory(int percent)
    {
        string name = percent == Presets[0]
            ? "mini-v2-" + percent + "-" + MiniArtworkPixels + "px"
            : "visual-" + percent;
        return Path.Combine(directory, name + "-text-beam-v5-" + TextBeamWidthScale.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
    }


	private void ApplyTheme(int percent, bool persist)
	{
		if (percent < Presets[0] || percent > 100)
		{
			throw new ArgumentOutOfRangeException("percent");
		}
		string text = CursorCacheDirectory(percent);
		Directory.CreateDirectory(text);
		string contents = LogonId();
		string[] entries = (persist ? null : WindowsScheme());
		Dictionary<Role, IntPtr> dictionary = new Dictionary<Role, IntPtr>();
		try
		{
			Role[] roles = Roles;
			foreach (Role role in roles)
			{
				string text2 = Path.Combine(text, role.Resource + ".cur");
				if (!File.Exists(text2))
				{
					string text3 = text2 + ".tmp";
					WriteCursor(text3, role, percent);
					File.Move(text3, text2);
				}
				IntPtr intPtr = LoadImage(IntPtr.Zero, text2, 2u, 96, 96, 16u);
				if (intPtr == IntPtr.Zero)
				{
					throw LastError("无法加载 " + role.Name);
				}
				if (role.Id == 0)
				{
					DestroyCursor(intPtr);
				}
				else
				{
					dictionary.Add(role, intPtr);
				}
			}
			using (RegistryKey registryKey = OpenCursors())
			{
				List<Setting> settings = Capture(registryKey);
				SaveBackup(settings);
				try
				{
					registryKey.SetValue("", "NaiwaCursors " + percent + "%", RegistryValueKind.String);
					registryKey.SetValue("Scheme Source", 0, RegistryValueKind.DWord);
					registryKey.SetValue("CursorBaseSize", 96, RegistryValueKind.DWord);
					Role[] roles2 = Roles;
					foreach (Role role2 in roles2)
					{
						registryKey.SetValue(role2.Name, Path.Combine(text, role2.Resource + ".cur"), RegistryValueKind.ExpandString);
					}
					Reload();
					Role[] roles3 = Roles;
					foreach (Role role3 in roles3)
					{
						if (dictionary.TryGetValue(role3, out var value))
						{
							dictionary.Remove(role3);
							if (!SetSystemCursor(value, role3.Id))
							{
								throw LastError("无法应用 " + role3.Name);
							}
						}
					}
					if (!persist)
					{
						WriteWindowsScheme(registryKey, entries);
					}
					File.WriteAllText(sizeFile, percent.ToString());
					File.WriteAllText(sessionFile, contents);
				}
				catch
				{
					WriteSettings(registryKey, settings);
					Reload();
					throw;
				}
			}
		}
		finally
		{
			foreach (IntPtr value2 in dictionary.Values)
			{
				DestroyCursor(value2);
			}
		}
	}

	internal void UseWindowsDefault()
	{
		string[] entries = WindowsScheme();
		using (RegistryKey key = OpenCursors())
		{
			List<Setting> settings = Capture(key);
			SaveBackup(settings);
			try
			{
				WriteWindowsScheme(key, entries);
				Reload();
				File.Delete(sessionFile);
				RemoveStartup();
			}
			catch
			{
				WriteSettings(key, settings);
				Reload();
				throw;
			}
		}
	}

	private static string[] WindowsScheme()
	{
		using (RegistryKey registryKey = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Control Panel\\Cursors\\Schemes"))
		{
			string text = ((registryKey == null) ? null : (registryKey.GetValue("Windows Aero", null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string));
			if (text == null)
			{
				throw new InvalidOperationException("找不到 Windows 默认指针方案。");
			}
			string[] array = text.Split(',');
			if (array.Length < Roles.Length)
			{
				throw new InvalidDataException("Windows 默认指针方案不完整。");
			}
			return array;
		}
	}

	private static void WriteWindowsScheme(RegistryKey key, string[] entries)
	{
		key.SetValue("", "@main.cpl,-1020", RegistryValueKind.String);
		key.SetValue("Scheme Source", 2, RegistryValueKind.DWord);
		key.SetValue("CursorBaseSize", 32, RegistryValueKind.DWord);
		for (int i = 0; i < Roles.Length; i++)
		{
			key.SetValue(Roles[i].Name, entries[i], RegistryValueKind.ExpandString);
		}
	}

	internal bool Restore()
	{
		if (!File.Exists(backup))
		{
			return false;
		}
		List<Setting> list = json.Deserialize<List<Setting>>(File.ReadAllText(backup));
		if (list == null)
		{
			throw new InvalidDataException("原指针备份无法读取。");
		}
		using (RegistryKey key = OpenCursors())
		{
			List<Setting> settings = Capture(key);
			try
			{
				WriteSettings(key, list);
				Reload();
				RemoveStartup();
				File.Delete(sessionFile);
				File.Delete(backup);
			}
			catch
			{
				WriteSettings(key, settings);
				Reload();
				throw;
			}
		}
		return true;
	}

	private static RegistryKey OpenCursors()
	{
		RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\Cursors", writable: true);
		if (registryKey == null)
		{
			throw new InvalidOperationException("无法打开当前用户的光标设置。");
		}
		return registryKey;
	}

	private void SaveBackup(List<Setting> settings)
	{
		if (!File.Exists(backup))
		{
			Directory.CreateDirectory(directory);
			string text = backup + ".app.tmp";
			File.WriteAllText(text, json.Serialize(settings));
			File.Move(text, backup);
		}
	}

	private static HashSet<string> SettingNames()
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		hashSet.Add("");
		hashSet.Add("Scheme Source");
		hashSet.Add("CursorBaseSize");
		HashSet<string> hashSet2 = hashSet;
		Role[] roles = Roles;
		foreach (Role role in roles)
		{
			hashSet2.Add(role.Name);
		}
		return hashSet2;
	}

	private static List<Setting> Capture(RegistryKey key)
	{
		List<Setting> list = new List<Setting>();
		string[] valueNames = key.GetValueNames();
		foreach (string text in valueNames)
		{
			if (Names.Contains(text))
			{
				list.Add(new Setting
				{
					Name = text,
					Kind = key.GetValueKind(text).ToString(),
					Value = key.GetValue(text, null, RegistryValueOptions.DoNotExpandEnvironmentNames)
				});
			}
		}
		return list;
	}

	private static void WriteSettings(RegistryKey key, List<Setting> settings)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (Setting setting in settings)
		{
			if (setting == null || !Names.Contains(setting.Name) || !hashSet.Add(setting.Name))
			{
				throw new InvalidDataException("原指针备份包含无效设置。");
			}
			RegistryValueKind registryValueKind = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), setting.Kind);
			object value = setting.Value;
			switch (registryValueKind)
			{
			case RegistryValueKind.String:
			case RegistryValueKind.ExpandString:
				value = Convert.ToString(value);
				break;
			case RegistryValueKind.DWord:
				value = Convert.ToInt32(value);
				break;
			case RegistryValueKind.QWord:
				value = Convert.ToInt64(value);
				break;
			case RegistryValueKind.Binary:
			case RegistryValueKind.MultiString:
			{
				List<object> list = new List<object>();
				foreach (object item in (IEnumerable)value)
				{
					list.Add(item);
				}
				value = ((registryValueKind != RegistryValueKind.Binary) ? ((Array)list.ConvertAll(Convert.ToString).ToArray()) : ((Array)list.ConvertAll(Convert.ToByte).ToArray()));
				break;
			}
			default:
				throw new InvalidDataException("原指针备份包含未知设置类型。");
			}
			key.SetValue(setting.Name, value, registryValueKind);
		}
		foreach (string name in Names)
		{
			if (!hashSet.Contains(name))
			{
				key.DeleteValue(name, throwOnMissingValue: false);
			}
		}
	}

	private static void WriteCursor(string path, Role role, int percent)
	{
		Assembly assembly = typeof(CursorTheme).Assembly;
		ushort num;
		ushort num2;
		using (BinaryReader binaryReader = new BinaryReader(assembly.GetManifestResourceStream(role.Resource + ".hotspot")))
		{
			num = binaryReader.ReadUInt16();
			num2 = binaryReader.ReadUInt16();
		}
		using (Stream stream = assembly.GetManifestResourceStream(role.Resource + ".png"))
		{
			using (Bitmap master = new Bitmap(stream))
			{
                if (role.Name == "IBeam")
                {
                    NarrowTextBeam(master);
                }

				using (BinaryWriter binaryWriter = new BinaryWriter(File.Create(path)))
				{
					binaryWriter.Write((ushort)0);
					binaryWriter.Write((ushort)2);
					binaryWriter.Write((ushort)ImageSizes.Length);
					List<byte[]> list = new List<byte[]>();
					int num3 = 6 + ImageSizes.Length * 16;
					int[] imageSizes = ImageSizes;
					foreach (int num4 in imageSizes)
					{
						bool flag = percent == Presets[0];
						int num5 = ArtworkSize(num4, percent);
						byte[] array = Render(master, num4, num5, flag, role.Name == "IBeam");
						list.Add(array);
						binaryWriter.Write((byte)(num4 % 256));
						binaryWriter.Write((byte)(num4 % 256));
						binaryWriter.Write((ushort)0);
						binaryWriter.Write((ushort)Math.Min(num5 - 1, Math.Round((double)(num * num5) / 256.0)));
						binaryWriter.Write((ushort)Math.Min(num5 - 1, Math.Round((double)(num2 * num5) / 256.0)));
						binaryWriter.Write(array.Length);
						binaryWriter.Write(num3);
						num3 += array.Length;
					}
					foreach (byte[] item in list)
					{
						binaryWriter.Write(item);
					}
				}
			}
		}
	}

    // The center of the I-beam stem retains this fraction of its original width.
    private const double TextBeamWidthScale = 0.4;

    private static void NarrowTextBeam(Bitmap master)
    {
        // Coordinates are relative to text_select.png. Keep the cap shapes and the hotspot at x = 106 / 256.
        const double center = 106.0 / 256.0;
        const double originalHalfWidth = 0.086;
        var row = new Color[master.Width];
        for (int y = 0; y < master.Height; y++)
        {
            double height = (y + 0.5) / master.Height;
            double taper = Math.Min(1.0, Math.Min((height - 0.11) / 0.10, (0.90 - height) / 0.10));
            if (taper <= 0)
                continue;

            for (int x = 0; x < row.Length; x++)
                row[x] = master.GetPixel(x, y);

            double halfWidth = originalHalfWidth * (1.0 - (1.0 - TextBeamWidthScale) * taper);
            for (int x = 0; x < row.Length; x++)
            {
                double position = (x + 0.5) / row.Length - center;
                double distance = Math.Abs(position);
                double limit = position < 0 ? center : 1.0 - center;
                double sourceDistance = distance <= halfWidth
                    ? distance * originalHalfWidth / halfWidth
                    : originalHalfWidth + (distance - halfWidth) * (limit - originalHalfWidth) / (limit - halfWidth);
                int sourceX = (int)((center + Math.Sign(position) * sourceDistance) * row.Length);
                master.SetPixel(x, y, row[Math.Min(row.Length - 1, Math.Max(0, sourceX))]);
            }
        }
    }

	private static byte[] Render(Bitmap master, int side, int edge, bool mini, bool textSelection)
	{
		using (Bitmap bitmap = new Bitmap(side, side, PixelFormat.Format32bppArgb))
		{
			using (MemoryStream memoryStream = new MemoryStream())
			{
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					using (ImageAttributes imageAttributes = new ImageAttributes())
					{
						graphics.CompositingMode = CompositingMode.SourceCopy;
						graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
						graphics.PixelOffsetMode = PixelOffsetMode.Half;
						imageAttributes.SetWrapMode(WrapMode.TileFlipXY);
						if (mini)
						{
							using (Bitmap image = RenderMini(master, edge, imageAttributes))
							{
								graphics.DrawImageUnscaled(image, 0, 0);
							}
						}
						else
						{
							graphics.DrawImage(master, new Rectangle(0, 0, edge, edge), 0, 0, master.Width, master.Height, GraphicsUnit.Pixel, imageAttributes);
						}
						if (textSelection)
						{
							
						ApplyTextSelectionOpacity(bitmap, edge);
						}
						bitmap.Save(memoryStream, ImageFormat.Png);
						return memoryStream.ToArray();
					}
				}
			}
		}
	}

    private const float TextMascotOpacity = 0.45f;

    private static void ApplyTextSelectionOpacity(Bitmap bitmap, int edge)
    {
        for (int y = 0; y < edge; y++)
        {
            for (int x = 0; x < edge; x++)
            {
                Color pixel = bitmap.GetPixel(x, y);
                if (pixel.A != 0)
                {
                    double u = (x + 0.5) / edge;
                    double v = (y + 0.5) / edge;
                    // Limit the neutral-color mask to the I shape so the frog's eyes also fade.
                    bool inBeam = v < 0.12 ? u >= 0.18 && u <= 0.66
                        : v > 0.86 ? u >= 0.22 && u <= 0.66
                        : Math.Abs(u - 106.0 / 256.0) <= Math.Max(0.086, 0.5 / edge);
                    int warmth = Math.Max(0, pixel.G - pixel.B);
                    float beamWeight = inBeam ? Math.Max(0f, Math.Min(1f, (30f - warmth) / 22f)) : 0f;
                    float opacity = TextMascotOpacity + (1f - TextMascotOpacity) * beamWeight;
                    int alpha = (int)Math.Round(pixel.A * opacity);
                    bitmap.SetPixel(x, y, Color.FromArgb(alpha, pixel));
                }
            }
        }
    }


	private static Bitmap RenderMini(Bitmap master, int edge, ImageAttributes attributes)
	{
		int num = edge * 4;
		using (Bitmap bitmap = new Bitmap(num, num, PixelFormat.Format32bppArgb))
		{
			using (Graphics graphics = Graphics.FromImage(bitmap))
			{
				graphics.CompositingMode = CompositingMode.SourceCopy;
				graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
				graphics.PixelOffsetMode = PixelOffsetMode.Half;
				graphics.DrawImage(master, new Rectangle(0, 0, num, num), 0, 0, master.Width, master.Height, GraphicsUnit.Pixel, attributes);
			}
			Color[,] array = new Color[edge, edge];
			for (int i = 0; i < edge; i++)
			{
				for (int j = 0; j < edge; j++)
				{
					int num2 = 0;
					int num3 = 0;
					int num4 = 0;
					int num5 = 0;
					for (int k = 0; k < 4; k++)
					{
						for (int l = 0; l < 4; l++)
						{
							Color pixel = bitmap.GetPixel(j * 4 + l, i * 4 + k);
							num2 += pixel.A;
							num3 += pixel.R * pixel.A;
							num4 += pixel.G * pixel.A;
							num5 += pixel.B * pixel.A;
						}
					}
					if (num2 > 0)
					{
						ref Color reference = ref array[j, i];
						reference = Color.FromArgb((num2 + 8) / 16, num3 / num2, num4 / num2, num5 / num2);
					}
				}
			}
			Bitmap bitmap2 = new Bitmap(edge, edge, PixelFormat.Format32bppArgb);
			for (int m = 0; m < edge; m++)
			{
				for (int n = 0; n < edge; n++)
				{
					Color color = array[n, m];
					if (color.A != 0)
					{
						Color[] array2 = new Color[4]
						{
							array[Math.Max(0, n - 1), m],
							array[Math.Min(edge - 1, n + 1), m],
							array[n, Math.Max(0, m - 1)],
							array[n, Math.Min(edge - 1, m + 1)]
						};
						int num6 = 0;
						int num7 = 0;
						int num8 = 0;
						int num9 = 0;
						Color[] array3 = array2;
						for (int num10 = 0; num10 < array3.Length; num10++)
						{
							Color color2 = array3[num10];
							num6 += color2.A;
							num7 += color2.R * color2.A;
							num8 += color2.G * color2.A;
							num9 += color2.B * color2.A;
						}
						bitmap2.SetPixel(n, m, (num6 == 0) ? color : Color.FromArgb(color.A, Sharpen(color.R, num7 / num6), Sharpen(color.G, num8 / num6), Sharpen(color.B, num9 / num6)));
					}
				}
			}
			return bitmap2;
		}
	}

	private static int Sharpen(int center, int average)
	{
		return Math.Max(0, Math.Min(255, center + (center - average) / 4));
	}

	private static string LogonId()
	{
		using (WindowsIdentity windowsIdentity = WindowsIdentity.GetCurrent())
		{
			byte[] array = new byte[64];
			if (!GetTokenInformation(windowsIdentity.Token, 10, array, (uint)array.Length, out var _))
			{
				throw LastError("无法读取 Windows 登录会话");
			}
			return BitConverter.ToUInt64(array, 8).ToString("X16");
		}
	}

	private static void Reload()
	{
		if (!SystemParametersInfo(87u, 0u, IntPtr.Zero, 0u))
		{
			throw LastError("无法刷新 Windows 指针");
		}
	}

	private static Exception LastError(string action)
	{
		Win32Exception ex = new Win32Exception(Marshal.GetLastWin32Error());
		return new InvalidOperationException(action + "。" + ex.Message, ex);
	}

	[DllImport("advapi32.dll", SetLastError = true)]
	private static extern bool GetTokenInformation(IntPtr token, int kind, byte[] data, uint capacity, out uint length);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool SystemParametersInfo(uint action, uint parameter, IntPtr data, uint flags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern IntPtr LoadImage(IntPtr instance, string path, uint type, int width, int height, uint flags);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool SetSystemCursor(IntPtr cursor, uint id);

	[DllImport("user32.dll")]
	private static extern bool DestroyCursor(IntPtr cursor);
}
