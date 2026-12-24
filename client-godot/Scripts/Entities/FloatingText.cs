using Godot;
using Mmo.Net.Proto;

/// Yükselip kaybolan hasar/iyileştirme yazısı. Kalabalıkta üst üste binmesin diye ekranda küçük rastgele kaydırma
/// alır; aynı hedefe yeni yazı gelince eskiler yukarı itilir, sayılar birbirini örtmez. Dirençli büyüde yanında küçük kalkan simgesi.
public partial class FloatingText : Node3D
{
    double _life;
    const double Duration = 1.1;
    const float Yuksel = 130f;   // ömrü boyunca yükselme (etiket pikseli: uzaklıktan bağımsız)
    const float AdPayi = 46f;    // adın üstünden başlar
    const int EnCok = 5;         // bir hedefin üstünde aynı anda okunur kalan yazı
    uint _target;
    float _it, _itHedef;         // yeni gelen yazılar bunu bu kadar yukarı itti
    float Boy => 62f * _buyuk;   // satır yüksekliği
    float Yer => AdPayi + _it + Yuksel * (float)(_life / Duration);

    // Ekran çözünürlüğünde çizilir (EkranYazisi.cs). Boyutlar "yazının pikseli": 0,0009 m, size ile büyür.
    EkranYazisi _yazi;
    string _metin = "";
    Color _renk;
    float _buyuk = 1f;
    Vector2 _kayma;
    Texture2D _icon; // direnç kalkanı (varsa)
    const float Birim = 0.0009f / EkranYazisi.PikselBoy;

    public override void _Ready() =>
        _yazi = EkranYazilari.Ekle(new EkranYazisi { Sahip = this, Boya = Ciz, Menzil = 1000f, Engelli = false, Dolu = true });

    void Ciz(CanvasItem ci, float k)
    {
        k *= Birim * _buyuk;
        EkranYazisi.Yaz(ci, k, _metin, 56, 14, _renk, new Color(0, 0, 0, 0.9f), EkranYazisi.Dikey.Orta, _kayma.X, _kayma.Y);
        if (_icon == null) return;
        float w = UiYazi.Kalin.GetStringSize(_metin, HorizontalAlignment.Left, -1, EkranYazisi.Punto(56, k)).X / k;
        EkranYazisi.Simge(ci, k, _icon, 44f, new Color(0.85f, 0.9f, 1f), _kayma.X + w * 0.5f + 28f, _kayma.Y);
    }

    // Hedef başına son yazılar: yeni gelen, henüz yükselmemiş olanın üstüne binmesin.
    static readonly System.Collections.Generic.Dictionary<uint, System.Collections.Generic.List<FloatingText>> Live = new();

    public static void Spawn(Node parent, Vector3 pos, string text, Color color, float size = 1f) =>
        Spawn(parent, 0, pos, text, color, size);

    // Telefon için havuz: biten yazı silinmez, gizlenip burada bekler; yeni yazı önce buradan alınır
    // (kalabalık dövüşte saniyede onlarca yazı yaratıp silmek yerine).
    static readonly System.Collections.Generic.Stack<FloatingText> Pool = new();
    const int PoolMax = 40;
    /// Havuzda bekliyor (görünmez, işlem görmüyor).
    public bool Idle { get; private set; }

    public static void Spawn(Node parent, uint target, Vector3 pos, string text, Color color, float size = 1f, Texture2D icon = null)
    {
        FloatingText t = null;
        while (Pool.Count > 0 && t == null)
        {
            var p = Pool.Pop();
            if (IsInstanceValid(p) && !p.IsQueuedForDeletion()) t = p;
        }
        t ??= new FloatingText();
        t._metin = text ?? "";
        t._renk = color;
        t._buyuk = size;
        t._icon = icon;
        t._life = 0;
        t.Idle = false;
        t.Visible = true;
        t.SetProcess(true);
        // Önce ağaca (başka düğümden geliyorsa _ExitTree aşağıdaki Live kaydını silmesin).
        if (t.GetParent() != parent)
        {
            t.GetParent()?.RemoveChild(t);
            parent.AddChild(t);
        }
        t._it = t._itHedef = 0;
        t._target = target;
        if (target != 0)
        {
            if (!Live.TryGetValue(target, out var list)) Live[target] = list = new();
            list.RemoveAll(x => !IsInstanceValid(x));
            // Yeniden eskiye: her yazı altındakinin üstüne sığacak kadar itilir. Hepsi aynı hızla yükseldiği için ara korunur.
            float ust = AdPayi + t.Boy * 0.5f;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var x = list[i];
                float yer = x._itHedef + x.Yer - x._it, gerek = ust + x.Boy * 0.5f;
                if (yer < gerek) x._itHedef += gerek - yer;
                ust = Mathf.Max(yer, gerek) + x.Boy * 0.5f;
                // Sürüye dalınca sayılar kule olmasın: beşinciden eskisi hemen söner.
                if (list.Count - i >= EnCok) x._life = Mathf.Max(x._life, Duration * 0.85);
            }
            list.Add(t);
        }
        // Ekranda küçük rastgele yan kaydırma; yazının kendi pikseliyle, büyük yazıda size'a bölünür.
        t._kayma = new Vector2((float)GD.RandRange(-26, 26) / size, 0);
        t.GlobalPosition = pos;
        t._yazi.Kaydir = AdPayi;
        t._yazi.Modulate = Colors.White;
        t._yazi.Scale = Vector2.One * t.Patlama();
        t._yazi.Yenile(true);
    }

    public override void _Process(double delta)
    {
        _life += delta;
        float k = (float)(_life / Duration);
        _it = Mathf.Lerp(_it, _itHedef, Mathf.Min(1f, (float)delta * 18f));
        _yazi.Kaydir = Yer;
        _yazi.Scale = Vector2.One * Patlama();
        _yazi.Modulate = new Color(1, 1, 1, Mathf.Max(0f, 1 - k * k));   // dış çizgi ve simge de birlikte söner
        if (_life >= Duration) Finish();
    }

    /// Vuruş hissi: yazı büyük belirir ve hemen yerine oturur; kritikte daha belirgin.
    float Patlama()
    {
        bool kritik = _buyuk > 1.2f;
        float sure = kritik ? 0.16f : 0.1f;
        float kalan = Mathf.Max(0f, 1f - (float)_life / sure);
        return 1f + (kritik ? 0.7f : 0.3f) * kalan * kalan;
    }

    /// Süresi biten yazı: havuz doluysa silinir, değilse gizlenip havuza girer.
    void Finish()
    {
        Unlist();
        if (Pool.Count >= PoolMax) { QueueFree(); return; }
        Idle = true;
        Visible = false;
        SetProcess(false);
        Pool.Push(this);
    }

    void Unlist()
    {
        if (_target != 0 && Live.TryGetValue(_target, out var list))
        {
            list.Remove(this);
            if (list.Count == 0) Live.Remove(_target);
        }
        _target = 0;
    }

    public override void _ExitTree() => Unlist();
}
