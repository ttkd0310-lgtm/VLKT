using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using VLKT.Core;
using VLKT.Core.Wiki;

namespace VLKT.UI;

/// <summary>
/// Wiki trong game (F5): cột trái là mục lục hoặc kết quả tìm, cột phải là trang. Nội dung do WikiBuilder dựng từ dữ liệu game,
/// chỉ dựng ở lần mở đầu tiên và khi người chơi đổi phím.
/// </summary>
public partial class WikiWindow : GameWindow
{
    private const float LeftWidth = 270, LabelWidth = 190;
    private readonly MainController _main;
    private readonly Stack<string> _history = new();
    private readonly List<Control> _blocks = new();
    private WikiBook? _book;
    private string _page = WikiBuilder.HomeId;
    private LineEdit _search = null!;
    private Button _back = null!;
    private Tree _tree = null!;
    private ScrollContainer _scroll = null!;
    private VBoxContainer _content = null!;
    private bool _syncingTree;

    public WikiWindow(MainController main)
    {
        _main = main;
        WindowId = "wiki"; WindowTitle = "Wiki Võ Lâm Kỳ Trận";
        HotkeyHint = Keybinds.Label("wiki");
        HelpText = "Gõ vào ô tìm kiếm để tra nhân vật, kỹ năng, boss, phụ bản hoặc vật phẩm. Gõ không dấu cũng được.";
        SetContentSize(new Vector2(1000, 580));
    }

    protected override void Build()
    {
        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 8);
        Body.AddChild(root);

        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 6);
        _back = ScreenKit.Small("‹ Quay lại", GoBack, 96);
        top.AddChild(_back);
        top.AddChild(ScreenKit.Small("Trang đầu", () => Go(WikiBuilder.HomeId), 90));
        top.AddChild(ScreenKit.Small("Nhánh của tôi", () =>
        {
            if (_main.Net.LocalSession?.Entity is { } hero) Go($"sect/{hero.SectId}/{hero.Branch}");
        }, 116));
        _search = new LineEdit { PlaceholderText = "Tìm boss, kỹ năng, phụ bản, vật phẩm...", ClearButtonEnabled = true, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _search.TextChanged += _ => FillTree();
        _search.TextSubmitted += _ => OpenFirstHit();
        top.AddChild(_search);
        root.AddChild(top);

        var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddThemeConstantOverride("separation", 10);
        root.AddChild(split);

        _tree = new Tree { HideRoot = true, Columns = 1, CustomMinimumSize = new Vector2(LeftWidth, 0), SizeFlagsVertical = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
        _tree.AddThemeFontSizeOverride("font_size", VlktTheme.FontSmall);
        _tree.AddThemeColorOverride("font_color", UiColors.Text);
        _tree.AddThemeColorOverride("font_selected_color", UiColors.GoldBright);
        _tree.AddThemeStyleboxOverride("panel", VlktTheme.Flat(UiColors.JadeDeep, UiColors.JadeDark, 4, 1, 6, 6));
        _tree.AddThemeStyleboxOverride("selected", VlktTheme.Flat(UiColors.JadeDark, UiColors.Jade, 3, 1, 0, 0));
        _tree.ItemSelected += OnTreeSelected;
        split.AddChild(_tree);

        _scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        split.AddChild(_scroll);
        var pad = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pad.AddThemeConstantOverride("margin_right", 12);
        _scroll.AddChild(pad);
        _content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _content.AddThemeConstantOverride("separation", 6);
        pad.AddChild(_content);

        Keybinds.Changed += Reload;
        TreeExiting += () => Keybinds.Changed -= Reload;
        Reload();
    }

    public override void OnOpened() => _search.CallDeferred(Control.MethodName.GrabFocus);

    /// <summary>Ô tìm kiếm giữ con trỏ nên HUD bỏ qua phím tắt; riêng phím wiki vẫn phải đóng được cửa sổ.</summary>
    public override void _Input(InputEvent @event)
    {
        if (!IsVisibleInTree() || !_search.HasFocus()) return;
        if (@event is not InputEventKey { Pressed: true, Echo: false } key || key.Keycode is < Key.F1 or > Key.F12 || Keybinds.ActionFor(key.Keycode) != "wiki") return;
        GetViewport().SetInputAsHandled();
        _main.Ui.Windows.Toggle("wiki");
    }

    private void Reload()
    {
        HotkeyHint = Keybinds.Label("wiki");
        var watch = Stopwatch.StartNew();
        _book = BuildBook();
        GD.Print($"[Wiki] {_book.Pages.Count} trang, dựng trong {watch.ElapsedMilliseconds} ms");
        FillTree();
        ShowPage(_page);
    }

    private WikiBook BuildBook()
    {
        var world = _main.World?.WorldSpawns;
        var spawns = world == null ? Enumerable.Empty<WikiSpawn>()
            : world.Npcs.Concat(world.WorldCreeps).Concat(world.WorldBosses).Select(s => new WikiSpawn(s.UnitId, s.X / 64.0, -s.Y / 64.0));
        var keys = Keybinds.Defaults.Where(d => !d.action.StartsWith("test_", StringComparison.Ordinal)).Select(d => (d.label, Keybinds.Label(d.action))).ToList();
        return WikiBuilder.Build(new WikiContext(_main.Content, spawns, Keybinds.Label, keys));
    }

    // ---------------- Cột trái ----------------

    private void FillTree()
    {
        if (_book == null) return;
        _syncingTree = true;
        _tree.Clear();
        var root = _tree.CreateItem();
        string query = _search.Text.Trim();
        if (query.Length > 0) FillHits(root, query);
        else FillIndex(root);
        _syncingTree = false;
        if (query.Length == 0) SelectInTree(_page);
        else if (root.GetFirstChild() is { } first) _tree.ScrollToItem(first);
    }

    private void FillHits(TreeItem root, string query)
    {
        var hits = _book!.Search(query);
        if (hits.Count == 0) Header(root, "Không tìm thấy. Thử từ ngắn hơn.");
        foreach (var h in hits)
        {
            string text = h.Block < 0 ? h.Page.Title : $"{h.Label}  ·  {h.Page.Title}";
            Leaf(root, text, h.Page.Id, h.Block).SetTooltipText(0, $"{h.Page.Category} › {h.Page.Title}" + (h.Block < 0 ? "" : $" › {h.Label}"));
        }
    }

    private void FillIndex(TreeItem root)
    {
        foreach (string cat in _book!.Categories)
        {
            var pages = _book.Pages.Where(p => p.Category == cat).ToList();
            var item = Header(root, cat);
            item.SetMetadata(0, "cat:" + cat);
            item.Collapsed = true;
            foreach (var group in pages.GroupBy(p => p.Group))
            {
                var parent = item;
                if (group.Key.Length > 0)
                {
                    parent = Header(item, group.Key);
                    parent.SetCustomColor(0, UiColors.JadeLight);
                    parent.Collapsed = true;
                }
                foreach (var p in group) Leaf(parent, p.Title, p.Id, -1);
            }
        }
    }

    private TreeItem Header(TreeItem parent, string text)
    {
        var i = _tree.CreateItem(parent);
        i.SetText(0, text);
        i.SetCustomColor(0, UiColors.GoldBright);
        return i;
    }

    private TreeItem Leaf(TreeItem parent, string text, string page, int block)
    {
        var i = _tree.CreateItem(parent);
        i.SetText(0, text);
        i.SetMetadata(0, page);
        i.SetMeta("block", block);
        return i;
    }

    private void OnTreeSelected()
    {
        if (_syncingTree || _tree.GetSelected() is not { } item) return;
        string id = item.GetMetadata(0).AsString();
        // Bấm vào tên mục hoặc nhóm: mở / gập ngay tại chỗ, không đổi trang đang đọc.
        if (id.Length == 0 || id.StartsWith("cat:", StringComparison.Ordinal))
        {
            item.Collapsed = !item.Collapsed;
            item.CallDeferred(TreeItem.MethodName.Deselect, 0);
            return;
        }
        Go(id, item.GetMeta("block", -1).AsInt32());
    }

    private void SelectInTree(string id)
    {
        for (var i = _tree.GetRoot()?.GetNextInTree(); i != null; i = i.GetNextInTree())
        {
            if (i.GetMetadata(0).AsString() != id) continue;
            _syncingTree = true;
            for (var p = i.GetParent(); p != null; p = p.GetParent()) p.Collapsed = false;
            i.Select(0);
            _tree.ScrollToItem(i);
            _syncingTree = false;
            return;
        }
    }

    // ---------------- Điều hướng ----------------

    /// <summary>Tra một từ khoá và mở ngay kết quả đầu (cũng dùng khi chụp thử giao diện).</summary>
    public void Search(string text)
    {
        _search.Text = text;
        FillTree();
        OpenFirstHit();
    }

    private void OpenFirstHit()
    {
        if (_book?.Search(_search.Text) is { Count: > 0 } hits) Go(hits[0].Page.Id, hits[0].Block);
    }

    public void Go(string id, int block = -1)
    {
        if (_book == null) return;
        if (id.StartsWith("cat:", StringComparison.Ordinal))
        {
            if (_book.Pages.FirstOrDefault(p => p.Category == id[4..]) is not { } first) return;
            id = first.Id;
        }
        if (_book.Find(id) == null) return;
        if (id != _page) _history.Push(_page);
        ShowPage(id, block);
        if (_search.Text.Trim().Length == 0) SelectInTree(id);
    }

    private void GoBack()
    {
        if (_history.Count == 0) return;
        string id = _history.Pop();
        ShowPage(id);
        if (_search.Text.Trim().Length == 0) SelectInTree(id);
    }

    private void ShowPage(string id, int block = -1)
    {
        if ((_book?.Find(id) ?? _book?.Find(WikiBuilder.HomeId)) is not { } page) return;
        _page = page.Id;
        _back.Disabled = _history.Count == 0;
        foreach (var c in _content.GetChildren()) { _content.RemoveChild(c); c.QueueFree(); }
        _blocks.Clear();
        AddTitle(page);
        foreach (var b in page.Blocks)
        {
            var control = WikiBlockView.Create(b, link => Go(link), LabelWidth);
            _content.AddChild(control);
            _blocks.Add(control);
        }
        _scroll.ScrollVertical = 0;
        if (block >= 0 && block < _blocks.Count) ScrollTo(_blocks[block]);
    }

    private void AddTitle(WikiPage page)
    {
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 10);
        if (page.Icon.Length > 0 && UiAssets.Load(page.Icon) is { } tex) head.AddChild(WikiBlockView.Icon(tex, 44));
        var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        text.AddThemeConstantOverride("separation", 0);
        text.AddChild(WikiBlockView.Wrapped(page.Title, VlktTheme.FontHeader, UiColors.GoldBright));
        string path = page.Group.Length > 0 ? $"{page.Category} › {page.Group}" : page.Category;
        text.AddChild(WikiBlockView.Wrapped(page.Subtitle.Length > 0 ? $"{path}  ·  {page.Subtitle}" : path, VlktTheme.FontSmall, UiColors.TextDim));
        head.AddChild(text);
        _content.AddChild(head);
    }

    /// <summary>Cuộn tới kết quả tìm và nháy sáng một lần. Đợi hai khung hình để chữ xuống dòng xong, vị trí mới đúng.</summary>
    private async void ScrollTo(Control target)
    {
        for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(target) || !target.IsInsideTree()) return;
        _scroll.ScrollVertical = (int)Mathf.Max(0, target.GlobalPosition.Y - _content.GlobalPosition.Y - 60);
        target.Modulate = new Color(1.6f, 1.5f, 1.0f);
        target.CreateTween().TweenProperty(target, "modulate", Colors.White, 1.2);
    }
}
