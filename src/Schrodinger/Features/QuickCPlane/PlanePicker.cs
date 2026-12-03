using System;
using System.Linq;
using Eto.Drawing;
using Eto.Forms;

namespace RhinoMspd.QuickCPlane;

internal sealed class PlanePicker : Dialog<string?>
{
    private readonly TextBox _search = new() { PlaceholderText = "搜索构造平面名称" };
    private readonly ListBox _list = new();
    private readonly Label _empty = new() { Text = "没有匹配的构造平面。", Visible = false };
    private readonly Button _restore = new() { Text = "恢复" };
    private readonly NamedPlane[] _planes;
    private NamedPlane[] _visible = Array.Empty<NamedPlane>();

    public PlanePicker(string viewportName, NamedPlane[] planes)
    {
        _planes = planes;
        Title = $"切换命名构造平面 · {viewportName}";
        ClientSize = new Size(420, 310);
        Resizable = true;
        DefaultButton = _restore;
        AbortButton = new Button { Text = "取消" };

        var layout = new DynamicLayout { Padding = new Padding(12), DefaultSpacing = new Size(8, 8) };
        layout.Add(_search);
        layout.Add(_list, yscale: true);
        layout.Add(_empty);
        layout.AddSeparateRow(null, _restore, AbortButton);
        Content = layout;

        _search.TextChanged += (_, _) => RefreshList();
        _search.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Down && _list.SelectedIndex >= 0)
            {
                _list.Focus();
                e.Handled = true;
            }
        };
        _list.SelectedIndexChanged += (_, _) => _restore.Enabled = SelectedName() != null;
        _list.Activated += (_, _) => Confirm();
        _restore.Click += (_, _) => Confirm();
        AbortButton.Click += (_, _) => Close(null);
        Shown += (_, _) => _search.Focus();
        RefreshList();
    }

    private void RefreshList()
    {
        _visible = NamedPlaneSelection.Filter(_planes, _search.Text ?? "");
        _list.DataStore = _visible.Select(item => new ListItem { Text = item.Name }).ToArray();
        _list.SelectedIndex = _visible.Length == 0 ? -1 : 0;
        _empty.Visible = _visible.Length == 0;
        _restore.Enabled = SelectedName() != null;
    }

    private string? SelectedName()
    {
        int index = _list.SelectedIndex;
        return (uint)index < (uint)_visible.Length ? _visible[index].Name : null;
    }

    private void Confirm()
    {
        string? name = SelectedName();
        if (name != null)
            Close(name);
    }
}
