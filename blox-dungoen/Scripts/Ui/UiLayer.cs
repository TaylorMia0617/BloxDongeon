using Godot;

namespace BloxDungoen.Ui;

/// <summary>页面顶层的绘制层：文字、按钮、进度条画在战场 / 卡片 / 弹窗之上，不接收鼠标。</summary>
public partial class UiLayer : Control
{
    public UiRuntime? Host;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        ClipContents = false;
    }

    public override void _Draw() => Host?.DrawFront(this);
}
