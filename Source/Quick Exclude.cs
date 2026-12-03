// Quick Exclude: add, remove, import and export Microsoft Defender path exclusions
// by CASK.exe - https://github.com/Caskexe
// Build with Build.bat (uses the C# compiler included with Windows 10)

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Quick Exclude")]
[assembly: AssemblyProduct("Quick Exclude")]
[assembly: AssemblyCompany("CASK.exe")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace QuickExclude
{
	// Reads the list through Defender's WMI provider
	static class Defender
	{
		const string Scope = @"root\Microsoft\Windows\Defender";

		public static List<string> GetExclusions()
		{
			var results = new List<string>();
			using (var searcher = new ManagementObjectSearcher(Scope, "SELECT * FROM MSFT_MpPreference"))
			{
				foreach (ManagementObject item in searcher.Get())
				{
					var paths = item["ExclusionPath"] as string[];
					if (paths != null)
						results.AddRange(paths);
				}
			}
			results.Sort(StringComparer.OrdinalIgnoreCase);
			return results;
		}

		public static void Add(IEnumerable<string> paths)
		{
			InBatches("Add", paths);
		}

		public static void Remove(IEnumerable<string> paths)
		{
			InBatches("Remove", paths);
		}

		// An environment variable holds about 32,000 characters, so long lists are sent in groups
		static void InBatches(string method, IEnumerable<string> paths)
		{
			var batch = new List<string>();
			int length = 0;
			foreach (string path in paths)
			{
				if (batch.Count > 0 && length + path.Length > 30000)
				{
					Invoke(method, string.Join("|", batch));
					batch.Clear();
					length = 0;
				}
				batch.Add(path);
				length += path.Length + 1;
			}
			if (batch.Count > 0)
				Invoke(method, string.Join("|", batch));
		}

		// Changes go through the Defender cmdlets (Add-MpPreference and Remove-MpPreference), run hidden.
		// Paths travel in an environment variable, so they are never parsed as part of the command.
		// They are separated by the pipe character, which Windows does not allow in a path.
		static void Invoke(string method, string joined)
		{
			string script = "try { " + method + "-MpPreference -ExclusionPath ($env:QE_PATH -split '[|]') -ErrorAction Stop } "
				+ "catch { [Console]::Error.WriteLine($_.Exception.Message); exit 1 }";
			var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
			{
				Arguments = "-NoProfile -NonInteractive -Command \"" + script + "\"",
				UseShellExecute = false,
				CreateNoWindow = true,
				RedirectStandardError = true
			};
			start.EnvironmentVariables["QE_PATH"] = joined;

			using (var process = Process.Start(start))
			{
				string error = process.StandardError.ReadToEnd().Trim();
				process.WaitForExit();
				if (process.ExitCode != 0)
					throw new InvalidOperationException(error.Length > 0 ? error : "PowerShell exited with code " + process.ExitCode);
			}
		}
	}

	// Path handling and the text file used for import and export
	static class ExclusionFile
	{
		// Removes the quotes added by Explorer's "Copy as path" and any trailing backslash
		public static string Trim(string raw)
		{
			string path = raw.Trim().Trim('"').Trim();
			if (path.Length > 3)
				path = path.TrimEnd('\\');
			return path;
		}

		// Only full paths, including those that start with a variable such as %ProgramFiles%
		public static bool IsFullPath(string path)
		{
			string expanded = Environment.ExpandEnvironmentVariables(path);
			if (expanded.IndexOf('|') >= 0)
				return false;
			bool drive = expanded.Length >= 3 && char.IsLetter(expanded[0]) && expanded[1] == ':' && expanded[2] == '\\';
			bool network = expanded.Length > 2 && expanded.StartsWith(@"\\");
			bool variable = path.Length > 2 && path[0] == '%' && path.IndexOf('%', 1) > 1;
			return drive || network || variable;
		}

		public static bool IsWholeDrive(string path)
		{
			string expanded = Environment.ExpandEnvironmentVariables(path);
			return expanded.Length <= 3 && expanded.Length >= 2 && expanded[1] == ':';
		}

		// Comparison key matching how Windows treats paths
		static string Key(string path)
		{
			return path.TrimEnd('\\').ToUpperInvariant();
		}

		public static bool Contains(IEnumerable<string> paths, string path)
		{
			foreach (string item in paths)
				if (Key(item) == Key(path))
					return true;
			return false;
		}

		public static void Write(string file, IEnumerable<string> paths)
		{
			var lines = new List<string> { "# Quick Exclude: Microsoft Defender path exclusions, one per line" };
			lines.AddRange(paths);
			File.WriteAllLines(file, lines.ToArray(), Encoding.UTF8);
		}

		// Works out what an import would change; nothing is applied here
		public static ImportPlan Plan(IEnumerable<string> lines, List<string> current, bool replace)
		{
			var plan = new ImportPlan();
			var wanted = new List<string>();
			foreach (string line in lines)
			{
				string text = line.Trim();
				if (text.Length == 0 || text.StartsWith("#"))
					continue;

				string path = Trim(text);
				// Entries Defender already holds are accepted as they are
				if (!IsFullPath(path) && !Contains(current, path))
					plan.Skipped.Add(text);
				else if (!Contains(wanted, path))
					wanted.Add(path);
			}

			plan.Found = wanted.Count;
			foreach (string path in wanted)
				if (!Contains(current, path))
					plan.Add.Add(path);
			if (replace)
				foreach (string path in current)
					if (!Contains(wanted, path))
						plan.Remove.Add(path);
			return plan;
		}
	}

	class ImportPlan
	{
		public int Found;
		public readonly List<string> Add = new List<string>();
		public readonly List<string> Remove = new List<string>();
		public readonly List<string> Skipped = new List<string>();
	}

	// Colours and control styles shared by every window
	static class Theme
	{
		public static readonly Color Teal = ColorTranslator.FromHtml("#1F4E5F");
		public static readonly Color DeepTeal = ColorTranslator.FromHtml("#163A47");
		public static readonly Color Amber = ColorTranslator.FromHtml("#F2B134");
		public static readonly Color Paper = ColorTranslator.FromHtml("#ECE8DF");
		public static readonly Color Field = ColorTranslator.FromHtml("#FBFAF7");
		public static readonly Color Ink = ColorTranslator.FromHtml("#1B1B1B");

		public static readonly Font Body = new Font("Segoe UI", 9.75f);
		public static readonly Font Heading = new Font("Bahnschrift", 11f, FontStyle.Bold);
		public static readonly Font Title = new Font("Bahnschrift", 18f, FontStyle.Bold);
		public static readonly Font Mono = new Font("Consolas", 10f);

		public static Button Button(string text, EventHandler action, bool primary = false)
		{
			var button = new Button { Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, Padding = new Padding(8, 2, 8, 2), Margin = new Padding(0, 0, 8, 0) };
			button.BackColor = primary ? Amber : Field;
			button.ForeColor = Ink;
			button.FlatAppearance.BorderColor = Teal;
			button.Click += action;
			return button;
		}

		public static Label Section(string text)
		{
			return new Label { Text = text, Font = Heading, ForeColor = Teal, AutoSize = true, Margin = new Padding(0, 0, 0, 6) };
		}

		public static Label Note(string text)
		{
			return new Label { Text = text, AutoSize = true, MaximumSize = new Size(600, 0), Margin = new Padding(0, 0, 0, 8) };
		}

		public static ListBox List()
		{
			return new ListBox { Dock = DockStyle.Fill, IntegralHeight = false, HorizontalScrollbar = true, Font = Mono, BackColor = Field, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 0, 0, 8) };
		}

		public static FlowLayoutPanel Row()
		{
			return new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0), WrapContents = false };
		}

		// A single column; the row numbered "stretch" takes the spare height
		public static TableLayoutPanel Column(int stretch, params Control[] controls)
		{
			var table = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = controls.Length + 1, BackColor = Paper };
			table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			for (int row = 0; row < controls.Length; row++)
			{
				table.RowStyles.Add(row == stretch ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
				table.Controls.Add(controls[row], 0, row);
			}
			table.RowStyles.Add(stretch < 0 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
			return table;
		}
	}

	// Shows exactly what an import will change before anything is applied
	class PreviewForm : Form
	{
		public PreviewForm(ImportPlan plan, Icon icon)
		{
			Text = "Review import";
			Icon = icon;
			Font = Theme.Body;
			AutoScaleDimensions = new SizeF(96f, 96f);
			AutoScaleMode = AutoScaleMode.Dpi;
			ClientSize = new Size(560, 360);
			MinimumSize = new Size(420, 280);
			StartPosition = FormStartPosition.CenterParent;
			ShowInTaskbar = false;
			MinimizeBox = false;

			var list = Theme.List();
			int drives = 0;
			foreach (string path in plan.Add)
			{
				list.Items.Add("ADD     " + path);
				if (ExclusionFile.IsWholeDrive(path))
					drives++;
			}
			foreach (string path in plan.Remove)
				list.Items.Add("REMOVE  " + path);
			foreach (string line in plan.Skipped)
				list.Items.Add("SKIP    " + line);

			string summary = plan.Add.Count + " to add, " + plan.Remove.Count + " to remove, " + plan.Skipped.Count + " skipped (not a full path)";
			if (drives > 0)
				summary += "\nThis includes " + drives + " whole drive(s), which would no longer be scanned.";

			var apply = Theme.Button("Apply changes", delegate { DialogResult = DialogResult.OK; }, true);
			apply.Enabled = plan.Add.Count + plan.Remove.Count > 0;
			var cancel = Theme.Button("Cancel", delegate { DialogResult = DialogResult.Cancel; });
			CancelButton = cancel;

			var buttons = Theme.Row();
			buttons.Controls.Add(apply);
			buttons.Controls.Add(cancel);
			Controls.Add(Theme.Column(1, Theme.Note(summary), list, buttons));
			ActiveControl = cancel;
		}
	}

	class MainForm : Form
	{
		const string GitHub = "https://github.com/CASKexe";

		readonly TextBox pathBox = new TextBox();
		readonly ListBox list = Theme.List();
		readonly Button addButton;
		readonly Button removeButton;
		readonly RadioButton merge = new RadioButton();
		readonly RadioButton replace = new RadioButton();
		readonly Label status = new Label();
		readonly Panel body = new Panel();
		readonly List<Button> tabs = new List<Button>();
		readonly List<Control> pages = new List<Control>();
		readonly FlowLayoutPanel strip = new FlowLayoutPanel();
		List<string> current = new List<string>();
		int selected;

		public MainForm(string startPath)
		{
			Text = "Quick Exclude";
			Font = Theme.Body;
			BackColor = Theme.Paper;
			AutoScaleDimensions = new SizeF(96f, 96f);
			AutoScaleMode = AutoScaleMode.Dpi;
			ClientSize = new Size(680, 500);
			MinimumSize = new Size(600, 460);
			StartPosition = FormStartPosition.CenterScreen;

			// Window and taskbar icon, embedded by the build script
			Icon = LoadIcon(32);

			addButton = Theme.Button("Add exclusion", AddClicked, true);
			removeButton = Theme.Button("Remove selected", RemoveClicked);
			removeButton.Enabled = false;

			// The fill control goes in first so the docked bars are laid out around it
			body.Dock = DockStyle.Fill;
			Controls.Add(body);

			strip.Dock = DockStyle.Top;
			strip.Height = 38;
			strip.BackColor = Theme.DeepTeal;
			strip.Padding = new Padding(12, 6, 0, 0);
			Controls.Add(strip);
			Controls.Add(Header());

			status.Dock = DockStyle.Bottom;
			status.Height = 28;
			status.AutoEllipsis = true;
			status.TextAlign = ContentAlignment.MiddleLeft;
			status.Padding = new Padding(12, 0, 0, 0);
			status.BackColor = Theme.DeepTeal;
			status.ForeColor = Color.White;
			Controls.Add(status);

			pathBox.Text = startPath;
			AddTab("Exclusions", ExclusionsPage());
			AddTab("Import and export", TransferPage());
			AddTab("About", AboutPage());
			ShowTab(0);

			Load += delegate { Reload(); };
		}

		static Icon LoadIcon(int size)
		{
			using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
				return new Icon(stream, size, size);
		}

		static Control Header()
		{
			var header = new Panel { Dock = DockStyle.Top, Height = 68, BackColor = Theme.Teal };
			header.Controls.Add(new PictureBox { Image = LoadIcon(40).ToBitmap(), SizeMode = PictureBoxSizeMode.CenterImage, BackColor = Theme.Paper, Bounds = new Rectangle(14, 10, 48, 48) });
			header.Controls.Add(new Label { Text = "QUICK EXCLUDE", Font = Theme.Title, ForeColor = Color.White, AutoSize = true, Location = new Point(72, 8) });
			header.Controls.Add(new Label { Text = "Microsoft Defender path exclusions", ForeColor = Theme.Amber, AutoSize = true, Location = new Point(75, 42) });
			return header;
		}

		// Tabs are flat square buttons; the selected one joins the page below it
		void AddTab(string title, Control page)
		{
			int index = pages.Count;
			var tab = new Button { Text = title, Font = Theme.Heading, AutoSize = true, Height = 32, FlatStyle = FlatStyle.Flat, Margin = new Padding(0, 0, 4, 0), Padding = new Padding(10, 0, 10, 0) };
			tab.FlatAppearance.BorderSize = 0;
			tab.Click += delegate { ShowTab(index); };
			tab.Paint += delegate(object sender, PaintEventArgs e)
			{
				if (selected == index)
					using (var brush = new SolidBrush(Theme.Amber))
						e.Graphics.FillRectangle(brush, 0, 0, tab.Width, 4);
			};
			tabs.Add(tab);
			strip.Controls.Add(tab);
			pages.Add(page);
			body.Controls.Add(page);
		}

		void ShowTab(int index)
		{
			selected = index;
			for (int i = 0; i < pages.Count; i++)
			{
				pages[i].Visible = i == index;
				tabs[i].BackColor = i == index ? Theme.Paper : Theme.DeepTeal;
				tabs[i].ForeColor = i == index ? Theme.Teal : Color.White;
				tabs[i].Invalidate();
			}
			// Enter adds the path only while its tab is showing
			AcceptButton = index == 0 ? addButton : null;
		}

		// Ctrl+Tab and Ctrl+Shift+Tab move between tabs
		protected override bool ProcessCmdKey(ref Message message, Keys keys)
		{
			if (keys == (Keys.Control | Keys.Tab) || keys == (Keys.Control | Keys.Shift | Keys.Tab))
			{
				int step = (keys & Keys.Shift) == Keys.Shift ? pages.Count - 1 : 1;
				ShowTab((selected + step) % pages.Count);
				return true;
			}
			return base.ProcessCmdKey(ref message, keys);
		}

		Control ExclusionsPage()
		{
			pathBox.Dock = DockStyle.Fill;
			pathBox.Font = Theme.Mono;
			pathBox.BackColor = Theme.Field;
			pathBox.BorderStyle = BorderStyle.FixedSingle;
			pathBox.Margin = new Padding(0, 0, 0, 8);

			var actions = Theme.Row();
			actions.Controls.Add(Theme.Button("Folder...", BrowseFolder));
			actions.Controls.Add(Theme.Button("File...", BrowseFile));
			actions.Controls.Add(addButton);

			var heading = Theme.Section("Current exclusions");
			heading.Margin = new Padding(0, 16, 0, 6);
			list.SelectedIndexChanged += delegate { removeButton.Enabled = list.SelectedItem != null; };

			var lower = Theme.Row();
			lower.Controls.Add(removeButton);
			lower.Controls.Add(Theme.Button("Refresh", delegate { Reload(); }));

			return Theme.Column(4, Theme.Section("Folder or file to exclude"), pathBox, actions, heading, list, lower);
		}

		Control TransferPage()
		{
			var export = Theme.Button("Export to file...", ExportClicked, true);
			var import = Theme.Button("Import from file...", ImportClicked, true);

			merge.Text = "Merge: add the paths in the file and keep existing exclusions";
			merge.AutoSize = true;
			merge.Checked = true;
			replace.Text = "Replace: make the exclusions match the file, removing all others";
			replace.AutoSize = true;
			replace.Margin = new Padding(3, 3, 3, 10);

			var importHeading = Theme.Section("Import");
			importHeading.Margin = new Padding(0, 28, 0, 6);

			return Theme.Column(-1,
				Theme.Section("Export"),
				Theme.Note("Saves the current path exclusions to a text file, one per line."),
				export,
				importHeading,
				Theme.Note("You can review every change before it is applied."),
				merge,
				replace,
				import);
		}

		Control AboutPage()
		{
			string version = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
			return Theme.Column(-1,
				Theme.Section("Quick Exclude"),
				Theme.Note("Version " + version),
				Link("Developer: CASK.exe", "CASK.exe"),
				Link("Open Source software. For license and source, see " + GitHub, GitHub));
		}

		// Opened through Explorer so the browser does not inherit administrator rights
		static LinkLabel Link(string text, string linked)
		{
			var label = new LinkLabel { Text = text, AutoSize = true, MaximumSize = new Size(600, 0), LinkColor = Theme.Teal, ActiveLinkColor = Theme.Ink, Margin = new Padding(0, 0, 0, 8) };
			label.LinkArea = new LinkArea(text.IndexOf(linked, StringComparison.Ordinal), linked.Length);
			label.LinkClicked += delegate { Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), GitHub); };
			return label;
		}

		void BrowseFolder(object sender, EventArgs e)
		{
			using (var dialog = new FolderBrowserDialog())
			{
				dialog.Description = "Choose a folder to exclude";
				if (Directory.Exists(Clean(pathBox.Text)))
					dialog.SelectedPath = Clean(pathBox.Text);
				if (dialog.ShowDialog(this) == DialogResult.OK)
					pathBox.Text = dialog.SelectedPath;
			}
		}

		void BrowseFile(object sender, EventArgs e)
		{
			using (var dialog = new OpenFileDialog())
			{
				dialog.Title = "Choose a file to exclude";
				dialog.DereferenceLinks = false;
				if (dialog.ShowDialog(this) == DialogResult.OK)
					pathBox.Text = dialog.FileName;
			}
		}

		// Typed paths also have variables such as %ProgramFiles% expanded
		static string Clean(string raw)
		{
			return ExclusionFile.Trim(Environment.ExpandEnvironmentVariables(raw));
		}

		void AddClicked(object sender, EventArgs e)
		{
			string path = Clean(pathBox.Text);
			if (path.Length == 0)
				return;

			// Only full paths, so nothing resolves against an unexpected working folder
			if (!ExclusionFile.IsFullPath(path))
			{
				status.Text = "Enter a full path, such as D:\\Projects";
				return;
			}

			// Confirm the unusual cases: a whole drive, or something that does not exist yet
			if (ExclusionFile.IsWholeDrive(path) && !Confirm("This excludes the whole of drive " + path + " from scanning. Continue?"))
				return;
			if (!File.Exists(path) && !Directory.Exists(path) && !Confirm("That path does not exist. Add it anyway?"))
				return;

			if (Apply(new List<string> { path }, new List<string>()))
			{
				status.Text = "Added: " + path;
				pathBox.Clear();
			}
		}

		void RemoveClicked(object sender, EventArgs e)
		{
			var path = list.SelectedItem as string;
			if (path != null && Confirm("Remove this exclusion?\n\n" + path) && Apply(new List<string>(), new List<string> { path }))
				status.Text = "Removed: " + path;
		}

		void ExportClicked(object sender, EventArgs e)
		{
			if (!Reload())
				return;
			if (current.Count == 0)
			{
				status.Text = "There are no exclusions to export";
				return;
			}

			using (var dialog = new SaveFileDialog { Title = "Export exclusions", Filter = "Text files (*.txt)|*.txt", FileName = "Defender exclusions.txt" })
			{
				if (dialog.ShowDialog(this) != DialogResult.OK)
					return;
				try
				{
					ExclusionFile.Write(dialog.FileName, current);
					status.Text = "Exported " + current.Count + " to " + dialog.FileName;
				}
				catch (Exception error)
				{
					ShowError(error);
				}
			}
		}

		void ImportClicked(object sender, EventArgs e)
		{
			ImportPlan plan;
			using (var dialog = new OpenFileDialog { Title = "Import exclusions", Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*" })
			{
				if (dialog.ShowDialog(this) != DialogResult.OK || !Reload())
					return;
				try
				{
					plan = ExclusionFile.Plan(File.ReadAllLines(dialog.FileName), current, replace.Checked);
				}
				catch (Exception error)
				{
					ShowError(error);
					return;
				}
			}

			// An empty or unrelated file must never clear the whole list
			if (plan.Found == 0)
			{
				status.Text = "No usable paths in that file. Nothing was changed.";
				return;
			}
			if (plan.Add.Count + plan.Remove.Count + plan.Skipped.Count == 0)
			{
				status.Text = "The exclusions already match that file";
				return;
			}

			using (var preview = new PreviewForm(plan, Icon))
				if (preview.ShowDialog(this) != DialogResult.OK)
					return;

			if (Apply(plan.Add, plan.Remove))
				status.Text = "Import complete: " + plan.Add.Count + " added, " + plan.Remove.Count + " removed";
		}

		bool Confirm(string message)
		{
			return MessageBox.Show(this, message, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
		}

		void ShowError(Exception error)
		{
			status.Text = "Failed: " + error.Message;
			MessageBox.Show(this, error.ToString(), "Quick Exclude error (Ctrl+C copies this)", MessageBoxButtons.OK, MessageBoxIcon.Error);
		}

		// Adds before removing, then re-reads the list because policy can silently ignore a request
		bool Apply(List<string> add, List<string> remove)
		{
			UseWaitCursor = true;
			status.Text = "Working...";
			status.Refresh();
			try
			{
				Defender.Add(add);
				Defender.Remove(remove);
				if (!Reload())
					return false;

				bool applied = add.TrueForAll(path => ExclusionFile.Contains(current, path))
					&& !remove.Exists(path => ExclusionFile.Contains(current, path));
				if (!applied)
					status.Text = "Defender did not apply every change. Check Tamper Protection or group policy.";
				return applied;
			}
			catch (Exception error)
			{
				// Part of an import may have gone through, so show the real state
				Reload();
				ShowError(error);
				return false;
			}
			finally
			{
				UseWaitCursor = false;
			}
		}

		bool Reload()
		{
			try
			{
				current = Defender.GetExclusions();
				list.Items.Clear();
				foreach (var path in current)
					list.Items.Add(path);
				removeButton.Enabled = false;
				status.Text = current.Count + (current.Count == 1 ? " exclusion" : " exclusions");
				return true;
			}
			catch (Exception error)
			{
				status.Text = "Could not read Defender settings: " + error.Message;
				return false;
			}
		}
	}

	static class Program
	{
		[DllImport("user32.dll")]
		static extern bool SetProcessDPIAware();

		// A path passed as an argument (e.g. dropped onto the exe) only fills the box
		[STAThread]
		static void Main(string[] args)
		{
			string startPath = args.Length > 0 ? args[0] : "";

			// Changing exclusions needs administrator rights, so relaunch through the UAC prompt
			var principal = new WindowsPrincipal(WindowsIdentity.GetCurrent());
			if (!principal.IsInRole(WindowsBuiltInRole.Administrator))
			{
				var start = new ProcessStartInfo(Application.ExecutablePath) { UseShellExecute = true, Verb = "runas" };
				if (startPath.Length > 0)
					start.Arguments = "\"" + startPath.TrimEnd('\\') + (startPath.EndsWith("\\") ? "\\\\" : "") + "\"";
				try
				{
					Process.Start(start);
				}
				catch (Win32Exception)
				{
					// The UAC prompt was cancelled
				}
				return;
			}

			SetProcessDPIAware();
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.Run(new MainForm(startPath));
		}
	}
}
