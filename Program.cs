using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.IO.Compression;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        using var window = new Form { Icon = appIcon, Text = "牢许压缩", ClientSize = new Size(660, 350), MinimumSize = new Size(560, 300), StartPosition = FormStartPosition.CenterScreen };
        var toolbar = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Padding = new Padding(6, 4, 6, 4) };
        var choose = toolbar.Items.Add("添加文件…");
        var folders = toolbar.Items.Add("添加文件夹…");
        var remove = toolbar.Items.Add("移除");
        remove.Enabled = false;
        var files = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = true, AllowDrop = true };
        files.Columns.Add("名称", 300);
        files.Columns.Add("大小", 110, HorizontalAlignment.Right);
        files.Columns.Add("修改时间", 180);
        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        var pack = new Button { Text = "开始压缩…", AutoSize = true, Enabled = false };
        footer.Controls.Add(pack);
        footer.Controls.Add(new Label { Text = "压缩格式   ZIP", AutoSize = true, Margin = new Padding(6, 8, 14, 0) });
        var status = new StatusStrip();
        var message = status.Items.Add("就绪");
        void UpdateControls() {
            pack.Enabled = files.Items.Count > 0;
            remove.Enabled = files.SelectedItems.Count > 0;
            message.Text = pack.Enabled ? $"{files.Items.Count} 个项目" : "就绪";
        }
        void AddPaths(IEnumerable<string> paths) {
            try {
                foreach (var path in paths) {
                    FileSystemInfo item = Directory.Exists(path) ? new DirectoryInfo(path) : new FileInfo(path);
                    if (files.Items.ContainsKey(item.FullName)) continue;
                    string size = item is FileInfo file ? file.Length.ToString("N0") + " B" : "文件夹";
                    files.Items.Add(new ListViewItem(new[] { item.Name, size, item.LastWriteTime.ToString("yyyy-MM-dd HH:mm") }) { Name = item.FullName });
                }
            } catch (Exception error) { MessageBox.Show(window, error.Message, "添加失败"); }
            UpdateControls();
        }
        choose.Click += (_, _) => {
            using var dialog = new OpenFileDialog { Title = "添加文件", Multiselect = true };
            if (dialog.ShowDialog(window) == DialogResult.OK) AddPaths(dialog.FileNames);
        };
        folders.Click += (_, _) => {
            using var dialog = new FolderBrowserDialog { Multiselect = true };
            if (dialog.ShowDialog(window) == DialogResult.OK) AddPaths(dialog.SelectedPaths);
        };
        files.DragEnter += (_, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        files.DragDrop += (_, e) => {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) AddPaths(paths);
        };
        files.SelectedIndexChanged += (_, _) => UpdateControls();
        remove.Click += (_, _) => {
            foreach (var row in files.SelectedItems.Cast<ListViewItem>().ToArray()) row.Remove();
            UpdateControls();
        };
        if (args.SequenceEqual(new[] { "--selection" })) {
            using var input = new StreamReader(Console.OpenStandardInput(), System.Text.Encoding.Unicode);
            AddPaths(input.ReadToEnd().Split('\0', StringSplitOptions.RemoveEmptyEntries));
        } else AddPaths(args);
        pack.Click += (_, _) => {
            var sources = files.Items.Cast<ListViewItem>().Select(row => row.Name).ToArray();
            string name = sources.Length == 1 ? Path.GetFileName(sources[0]) : "压缩文件";
            using var dialog = new SaveFileDialog { Title = "保存压缩文件", Filter = "ZIP 压缩文件 (*.zip)|*.zip", FileName = name + ".zip", InitialDirectory = Path.GetDirectoryName(sources[0]), OverwritePrompt = false };
            if (dialog.ShowDialog(window) != DialogResult.OK) return;
            try {
                CreatePackage(sources, dialog.FileName);
                message.Text = "压缩完成　" + Path.GetFileName(dialog.FileName);
                MessageBox.Show(window, $"压缩包已保存到\n{dialog.FileName}", "压缩完成", MessageBoxButtons.OK, MessageBoxIcon.Information);
            } catch (Exception error) { MessageBox.Show(window, error.Message, "压缩失败"); }
        };
        window.Controls.Add(files);
        window.Controls.Add(footer);
        window.Controls.Add(toolbar);
        window.Controls.Add(status);
        Application.Run(window);
    }

    public static void CreatePackage(string source, string destination) => CreatePackage(new[] { source }, destination);

    public static void CreatePackage(string[] sources, string destination)
    {
        if (sources.Length == 0) throw new ArgumentException("请先添加文件或文件夹。");
        if (File.Exists(destination)) throw new IOException("目标文件已存在，请另选名称。");
        var roots = sources.Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string temp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(destination)), Guid.NewGuid() + ".tmp");
        try {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create)) {
                foreach (string root in roots) {
                    if (roots.Any(parent => root.StartsWith(Path.TrimEndingDirectorySeparator(parent) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))) continue;
                    string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(root));
                    if (name.Length == 0) name = "磁盘";
                    if (!names.Add(name)) throw new IOException($"所选项目中有同名项“{name}”，请分别打包或选择其上级文件夹。");
                    WriteItem(zip, root, name, temp);
                }
            }
            File.Move(temp, destination);
        } finally { File.Delete(temp); }
    }

    static void WriteItem(ZipArchive zip, string path, string entryName, string temp)
    {
        if (string.Equals(temp, path, StringComparison.OrdinalIgnoreCase)) return;
        var attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.Directory) == 0) {
            zip.CreateEntry(entryName, CompressionLevel.NoCompression);
            return;
        }
        zip.CreateEntry(entryName + "/");
        if ((attributes & FileAttributes.ReparsePoint) != 0) return;
        foreach (string child in Directory.EnumerateFileSystemEntries(path))
            WriteItem(zip, child, entryName + "/" + Path.GetFileName(child), temp);
    }
}
