#if TOOLS
using Godot;

[Tool]
public partial class AssetForgePlugin : EditorPlugin
{
    private EditorDock? _dock;

    public override void _EnterTree()
    {
        _dock = new EditorDock
        {
            Title = "资产工坊",
            DefaultSlot = EditorDock.DockSlot.RightUl,
            Closable = true
        };
        _dock.AddChild(new AssetForgeDock());
        AddDock(_dock);
        GD.Print("[AssetForge] 资产工坊已挂载到编辑器。");
    }

    public override void _ExitTree()
    {
        if (_dock == null) return;
        RemoveDock(_dock);
        _dock.QueueFree();
        _dock = null;
    }
}
#endif
