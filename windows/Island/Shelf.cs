using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static Isoletta.Kit;
using Path = System.IO.Path;

namespace Isoletta;

// Files dropped on Ada wait here until they are dragged somewhere else.
// Only the paths are kept, in memory. The files are never moved, copied or deleted by Isoletta.
internal sealed class Shelf
{
    public const int Limit = 10;
    readonly List<string> items = [];
    public IReadOnlyList<string> Items => items;
    public int Count => items.Count;

    // Newest first. Returns how many did not fit.
    public int Add(IEnumerable<string> dropped)
    {
        string[] paths = [.. dropped];
        var there = Existing(paths);
        int left = 0;
        foreach (var path in paths)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !there.Contains(path)) continue;
            int known = items.FindIndex(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
            if (known >= 0) { items.RemoveAt(known); items.Insert(0, path); }
            else if (items.Count >= Limit) left++;
            else items.Insert(0, path);
        }
        return left;
    }

    internal void Sample(params string[] paths) { items.Clear(); items.AddRange(paths); }
    public void Remove(string path) => items.Remove(path);
    public void Clear() => items.Clear();
    public void Prune() { var there = Existing(items); items.RemoveAll(p => !there.Contains(p)); }

    internal static Func<string, bool> Probe = path => File.Exists(path) || Directory.Exists(path);
    const int Patience = 150;

    // A share that went away can take half a minute to answer. Without an answer the item stays, and the interface goes on.
    internal static HashSet<string> Existing(IEnumerable<string> paths)
    {
        var asked = paths.Distinct().Select(p => (Path: p, Answer: Remote(p) ? Task.Run(() => Probe(p)) : Task.FromResult(Probe(p)))).ToArray();
        try { Task.WaitAll([.. asked.Select(a => (Task)a.Answer)], Patience); }
        catch (AggregateException) { }
        return [.. asked.Where(a => !a.Answer.IsCompletedSuccessfully || a.Answer.Result).Select(a => a.Path)];
    }
    internal static bool Exists(string path) => Existing([path]).Count > 0;

    internal static bool Remote(string path)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
        try { return new DriveInfo(path[..1]).DriveType == DriveType.Network; }
        catch (Exception) { return false; }
    }
}

internal sealed partial class Sidebar
{
    readonly Shelf shelf = new();

    sealed partial class IslandWindow
    {
        bool draggingOut;

        void AcceptFiles()
        {
            root.AllowDrop = true;
            void Offer(DragEventArgs e)
            {
                e.Handled = true;
                bool files = !draggingOut && e.Data.GetDataPresent(DataFormats.FileDrop) && e.AllowedEffects.HasFlag(DragDropEffects.Copy);
                e.Effects = files ? DragDropEffects.Copy : DragDropEffects.None;
                if (!files) return;
                collapse.Stop();
                if (!expanded || view != "shelf") Expand("shelf");
            }
            root.DragEnter += (_, e) => Offer(e);
            root.DragOver += (_, e) => Offer(e);
            root.DragLeave += (_, _) => { if (expanded && !draggingOut) collapse.Start(); };
            root.Drop += (_, e) =>
            {
                e.Handled = true;
                e.Effects = DragDropEffects.None;
                if (draggingOut || e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
                e.Effects = DragDropEffects.Copy;
                int left = host.shelf.Add(files);
                Expand("shelf");
                if (left > 0) host.Message(Tr($"Raf en çok {Shelf.Limit} öğe alır", $"The shelf holds up to {Shelf.Limit} items"));
            };
        }

        void DragOut(UIElement source, string[] paths)
        {
            var there = Shelf.Existing(paths);
            paths = [.. paths.Where(there.Contains)];
            if (paths.Length == 0) { host.shelf.Prune(); Draw(); return; }
            var list = new StringCollection();
            list.AddRange(paths);
            var data = new DataObject();
            data.SetFileDropList(list);
            draggingOut = true;
            // Move is not offered, so the original always stays where it was.
            try { DragDrop.DoDragDrop(source, data, DragDropEffects.Copy | DragDropEffects.Link); }
            catch (Exception) { host.Message(Tr("Dosya sürüklenemedi", "Could not drag the file")); }
            finally { draggingOut = false; }
            if (!expanded || root.IsMouseOver) return;
            // The pressed tile still has keyboard focus, which would keep Ada open.
            Keyboard.ClearFocus();
            collapse.Start();
        }

        // A press becomes a drag only after the system drag distance, so a click still opens.
        void MakeDraggable(Button button, Func<string[]> paths)
        {
            Point? pressed = null;
            button.PreviewMouseLeftButtonDown += (_, e) => pressed = e.GetPosition(root);
            button.PreviewMouseLeftButtonUp += (_, _) => pressed = null;
            button.PreviewMouseMove += (_, e) =>
            {
                if (pressed is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
                var now = e.GetPosition(root);
                if (Math.Abs(now.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(now.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                pressed = null;
                e.Handled = true;
                button.ReleaseMouseCapture();
                DragOut(button, paths());
            };
        }

        void ShelfCard()
        {
            var c = Frame(366, 216, "shelf");
            var items = host.shelf.Items;
            if (items.Count == 0)
            {
                c.At(Icon("tray", 28, Azure), 169, 27);
                Text(c, Tr("Dosyaları buraya sürükle", "Drag files here"), 26, 66, 314, 17, White, true, true);
                Text(c, Tr("Başka bir yere bırakana kadar burada bekler.", "They wait here until you drop them somewhere else."), 26, 96, 314, 13, Muted, false, true);
                Tabs(c, 167, "shelf");
                return;
            }
            Text(c, Tr($"Raf · {items.Count} öğe", items.Count == 1 ? "Shelf · 1 item" : $"Shelf · {items.Count} items"), 22, 10, 130, 14);
            string all = Tr("Hepsini sürükle", "Drag all");
            var bundle = c.At(ActionButton(all, Label(all, 12, White, true), 116, 25, () => CopyFiles([.. host.shelf.Items]), Tile), 154, 7);
            Describe(bundle, Tr("Hepsini sürükle · Tıklayınca kopyalar", "Drag all · Click to copy"));
            MakeDraggable(bundle, () => [.. host.shelf.Items]);
            string empty = Tr("Boşalt", "Clear");
            c.At(ActionButton(empty, Label(empty, 12, Muted, true), 70, 25, () => { host.shelf.Clear(); Draw(); }, Tile), 276, 7);
            for (int i = 0; i < items.Count; i++)
            {
                string path = items[i], name = Path.GetFileName(path.TrimEnd('\\'));
                if (name == "") name = path;
                var face = Surface(64, 60);
                var picture = face.At(new Image { Width = 32, Height = 32, Source = FileIcon.Of(path, host.preview || Shelf.Remote(path)), IsHitTestVisible = false }, 16, 4);
                if (picture.Source == null) face.At(Icon("tray", 26, Azure), 19, 7);
                var caption = face.At(Label(name, 10.5, "#D8D8DE"), 2, 40);
                caption.Width = 60;
                caption.TextAlignment = TextAlignment.Center;
                var tile = c.At(ActionButton(name, face, 64, 60, () => OpenFile(path)), 19 + i % 5 * 66, 37 + i / 5 * 63);
                Describe(tile, name + Tr(" · Tıkla aç, sürükle bırak", " · Click to open, drag to drop"));
                MakeDraggable(tile, () => [path]);
                tile.ContextMenu = Menu((Tr("Aç", "Open"), () => OpenFile(path)),
                    (Tr("Klasörde göster", "Show in folder"), () => Reveal(path)),
                    (Tr("Kopyala", "Copy"), () => CopyFiles([path])),
                    (Tr("Raftan kaldır", "Remove from shelf"), () => { host.shelf.Remove(path); Draw(); }));
                tile.PreviewKeyDown += (_, e) =>
                {
                    if (e.Key != Key.Delete) return;
                    e.Handled = true;
                    host.shelf.Remove(path);
                    Draw();
                    body?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                };
            }
            Tabs(c, 167, "shelf");
        }

        bool StillThere(string path)
        {
            if (Shelf.Exists(path)) return true;
            host.shelf.Prune();
            Draw();
            host.Message(Tr("Dosya artık yerinde değil", "The file is no longer there"));
            return false;
        }
        void OpenFile(string path) { if (StillThere(path)) host.Open(path); }
        void Reveal(string path)
        {
            if (!StillThere(path)) return;
            try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"").Dispose(); }
            catch (Exception) { host.Message(Tr("Klasör açılamadı", "Could not open the folder")); }
        }
        void CopyFiles(string[] paths)
        {
            var list = new StringCollection();
            var there = Shelf.Existing(paths);
            list.AddRange([.. paths.Where(there.Contains)]);
            if (list.Count == 0) return;
            try { Clipboard.SetFileDropList(list); host.Message(Tr("Kopyalandı", "Copied")); }
            catch (Exception) { host.Message(Tr("Panoya erişilemedi", "Could not access clipboard")); }
        }
    }
}

internal static class FileIcon
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Info
    {
        public IntPtr Icon; public int Index; public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string Type;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr SHGetFileInfo(string path, uint attributes, ref Info info, uint size, uint flags);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

    // The icon of a sample or a network file comes from the extension alone, so the file is not opened.
    public static ImageSource? Of(string path, bool sample = false)
    {
        var info = new Info();
        try
        {
            if (SHGetFileInfo(path, sample ? 0x80u : 0, ref info, (uint)Marshal.SizeOf<Info>(), sample ? 0x110u : 0x100u) == 0 || info.Icon == 0) return null;
            var image = Imaging.CreateBitmapSourceFromHIcon(info.Icon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        catch (Exception) { return null; }
        finally { if (info.Icon != 0) DestroyIcon(info.Icon); }
    }
}
