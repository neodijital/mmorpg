// Bütün ekranların ortak tabanı (giriş, kayıt, karakter, oyun içi).

using Godot;

public abstract partial class UiScreen : Control
{
    protected GameUI Ui { get; private set; }

    public void Init(GameUI ui)
    {
        Ui = ui;
        Build();
    }

    protected abstract void Build();
    public virtual void OnShow() { }
    public virtual void OnBack() { }
}
