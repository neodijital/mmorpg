using System;
using Godot;
using Mmo.Net.Proto;

/// Yuvarlak sınıf portresi ve seviye rozeti.
public partial class PortraitView : Control
{
    public CharacterClass Class;
    public int Level;

    public PortraitView(float size)
    {
        CustomMinimumSize = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public PortraitView() : this(140) { }

    public override void _EnterTree() => YuzPortre.Degisti += QueueRedraw;
    public override void _ExitTree() => YuzPortre.Degisti -= QueueRedraw;

    public void Set(CharacterClass cls, int level)
    {
        if (cls == Class && level == Level) return;
        Class = cls;
        Level = level;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float r = Mathf.Min(Size.X, Size.Y) / 2 * 0.88f;
        HudArt.Portrait(this, new Vector2(r * 1.02f, Size.Y / 2), r, Class, Level, YuzPortre.Resim);
    }
}
