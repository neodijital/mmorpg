// Uçan binek (ejderha): koşuda kısa bir süre sonra ayakları yerden kesilir, alçaktan süzülür; yavaşlayınca konar.
//
//   - Yalnız görünüş: sunucudaki yer, hız ve çarpışma yerdeki binekle aynıdır; yalnız gövde (ve binici) yükselir.
//   - Kalkışta burun yukarı, inişte ayaklar öne; havada gövde nefes alır gibi inip kalkar, dönüşte içe yatar.
//   - Klipler: Fly (kanat çırpma) ve Glide (süzülme) sırayla; yoksa Run oynar.
//   - Efektler (ElementFx.Binek.cs): kalkış ve inişte toz halkası, kanat uçlarında ışık izi, arkada kıvılcım.

using Godot;

public partial class MountView
{
    const float KalkisBekleme = 0.45f;   // bu kadar koşunca kalkar (sn)
    const float KalkisSuresi = 0.7f, InisSuresi = 0.5f;
    const float CirpmaSuresi = 2.4f, SuzulmeSuresi = 1.8f;

    string _fly, _glide;
    float _ucus;          // 0 yerde … 1 tam yükseklikte
    float _kosu;          // aralıksız koşu süresi
    bool _havada;
    float _havaSaat, _yatis, _burun, _sonYon;
    bool _yonVar;
    BoneAttachment3D _ucSol, _ucSag;
    Node3D _iz;

    /// Ayakları yerden kesik mi (iniş başlayınca hayır).
    public bool Havada => _havada;
    public Color IzRengi => _spec.Iz;

    void UcusKur(Skeleton3D skel)
    {
        if (_spec.Ucus <= 0f || skel == null) return;
        _ucSol = Uc("KanatUcSol");
        _ucSag = Uc("KanatUcSag");

        BoneAttachment3D Uc(string kemik)
        {
            if (skel.FindBone(kemik) < 0) return null;
            var b = new BoneAttachment3D { Name = kemik, BoneName = kemik };
            skel.AddChild(b);
            return b;
        }
    }

    /// Kanat ucunun dünyadaki yeri (ışık izi buradan çıkar). Kemiği olmayan modelde eyerin iki yanı.
    public Vector3 KanatUcu(bool sol)
    {
        var uc = sol ? _ucSol : _ucSag;
        return uc?.GlobalPosition ?? _body.ToGlobal(_spec.Saddle + new Vector3(sol ? 1.6f : -1.6f, 0.2f, -0.3f));
    }

    /// Havadayken true döner ve klibi kendisi seçer; false ise yer klipleri (Idle/Walk/Run) oynar.
    bool UcusGuncelle(bool kosuyor, float dt)
    {
        if (_spec.Ucus <= 0f) return false;
        _kosu = kosuyor ? _kosu + dt : 0f;
        bool yakin = ElementFx.Yakinda(GlobalPosition);
        bool havada = kosuyor && _kosu >= KalkisBekleme;
        if (havada != _havada)
        {
            _havada = havada;
            _havaSaat = 0f;
            // İnişte toz yere değince çıkar (aşağıda).
            if (havada && yakin) ElementFx.Toz(this, GlobalPosition, 1.1f);
        }
        float once = _ucus;
        _ucus = Mathf.MoveToward(_ucus, _havada ? 1f : 0f, dt / (_havada ? KalkisSuresi : InisSuresi));
        if (once > 0f && _ucus == 0f && yakin) ElementFx.Toz(this, GlobalPosition, 0.8f);
        if (_ucus <= 0f && !_havada)
        {
            if (once > 0f) _body.Transform = Transform3D.Identity;
            _yatis = _burun = 0f;
            _yonVar = false;
            return false;
        }

        _havaSaat += dt;
        float yuk = Mathf.SmoothStep(0f, 1f, _ucus);
        // Dönüş hızı (rad/sn) → içe yatış.
        float yon = GlobalRotation.Y;
        float donus = _yonVar && dt > 0f ? Mathf.AngleDifference(_sonYon, yon) / dt : 0f;
        _sonYon = yon;
        _yonVar = true;
        float k = 1f - Mathf.Exp(-dt * 5f);
        _yatis = Mathf.Lerp(_yatis, Mathf.Clamp(-donus * 0.16f, -0.4f, 0.4f), k);
        // Kalkarken burun yukarı, konarken ayaklar öne; düz uçuşta hafif öne eğik.
        float hedef = _havada ? (_ucus < 1f ? -0.24f : 0.05f) : -0.16f;
        _burun = Mathf.Lerp(_burun, hedef, k);
        float salinim = Mathf.Sin(_havaSaat * 2.6f) * 0.12f;
        var don = new Basis(Vector3.Back, _yatis * yuk) * new Basis(Vector3.Right, _burun * yuk);
        // Eyerin çevresinde döner: binici yana savrulmaz.
        var orta = new Vector3(0, _spec.Saddle.Y * 0.8f, 0);
        _body.Transform = new Transform3D(don, orta - don * orta + new Vector3(0, (_spec.Ucus + salinim) * yuk, 0));

        if (_havada)
        {
            bool suzul = _glide != null && _ucus >= 1f && _havaSaat % (CirpmaSuresi + SuzulmeSuresi) > CirpmaSuresi;
            Play(suzul ? _glide : _fly ?? _run);
            _anim.SpeedScale = _ucus < 1f && _current == _fly ? 1.5f : 1f;   // kalkışta kanatlar hızlı
        }
        if (_havada && yakin && !IsInstanceValid(_iz)) _iz = ElementFx.UcusIzi(this);
        return _havada;
    }
}
