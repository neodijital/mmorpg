// Hızlı savrulan silahın arkasında kısa, yarı saydam iz (vuruş hissi, 0.143.0). Silahın ağzı her karede örneklenir, aradaki
// yay Catmull-Rom ile yumuşatılır. Güç ucun hızından gelir: yavaş hazırlıkta iz yok, savuruşta belirir.
// Silah başına en çok bir çizim çağrısı; savuruş yokken görünmez.

using System.Collections.Generic;
using Godot;

public partial class SilahIzi : MeshInstance3D
{
    const double Omur = 0.13;
    const float EnAzHiz = 5f, TamHiz = 12f;   // ucun karaktere göre hızı (m/sn)
    const int Ara = 4;
    static ShaderMaterial _mat;

    readonly struct Ornek
    {
        public readonly Vector3 Dip, Uc;
        public readonly double An;
        public readonly float Guc;
        public Ornek(Vector3 dip, Vector3 uc, double an, float guc) { Dip = dip; Uc = uc; An = an; Guc = guc; }
    }

    readonly List<Ornek> _ornekler = new();
    readonly ImmediateMesh _mesh = new();
    Vector3 _sonUc;
    double _sonAn;

    public SilahIzi()
    {
        Name = "SilahIzi";
        TopLevel = true;
        CastShadow = ShadowCastingSetting.Off;
        Mesh = _mesh;
        _mat ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Silahlar/iz.gdshader") };
        MaterialOverride = _mat;
        Visible = false;
    }

    public bool Bos => _ornekler.Count == 0;

    /// Ağzın bu karedeki yeri (dünya). govde: karakterin yeri (yürüme hızı izi büyütmesin); ciz: yeni örnek alınsın mı.
    public void Ekle(Vector3 dip, Vector3 uc, Vector3 govde, Color renk, bool ciz)
    {
        double an = CharacterView.Saat;
        double dt = an - _sonAn;
        var goreli = uc - govde;
        float hiz = dt > 1e-4 && dt < 0.2 ? goreli.DistanceTo(_sonUc) / (float)dt : 0f;
        _sonUc = goreli;
        _sonAn = an;
        float guc = ciz ? Mathf.SmoothStep(EnAzHiz, TamHiz, hiz) : 0f;
        _ornekler.RemoveAll(o => an - o.An > Omur);
        if (guc > 0f || _ornekler.Count > 0) _ornekler.Add(new Ornek(dip, uc, an, guc));
        if (!_ornekler.Exists(o => o.Guc > 0f)) _ornekler.Clear();
        _mesh.ClearSurfaces();
        Visible = _ornekler.Count >= 2;
        if (!Visible) return;

        GlobalTransform = new Transform3D(Basis.Identity, govde);
        var c = renk.Lerp(Colors.White, 0.55f);
        _mesh.SurfaceBegin(Mesh.PrimitiveType.TriangleStrip);
        int n = _ornekler.Count;
        for (int i = 0; i < n - 1; i++)
        {
            Ornek a = _ornekler[Mathf.Max(i - 1, 0)], b = _ornekler[i], d = _ornekler[i + 1], e = _ornekler[Mathf.Min(i + 2, n - 1)];
            for (int k = 0; k < Ara || i == n - 2 && k == Ara; k++)
            {
                float t = k / (float)Ara;
                double yas = an - Mathf.Lerp(b.An, d.An, t);
                float y = Mathf.Clamp((float)(yas / Omur), 0f, 1f);
                float al = Mathf.Lerp(b.Guc, d.Guc, t) * (1f - y) * (1f - y) * 0.75f;
                Kose(b.Dip.CubicInterpolate(d.Dip, a.Dip, e.Dip, t) - govde, 0f, y, al);
                Kose(b.Uc.CubicInterpolate(d.Uc, a.Uc, e.Uc, t) - govde, 1f, y, al);
            }
        }
        _mesh.SurfaceEnd();

        void Kose(Vector3 p, float u, float y, float al)
        {
            _mesh.SurfaceSetColor(c with { A = al });
            _mesh.SurfaceSetUV(new Vector2(u, y));
            _mesh.SurfaceAddVertex(p);
        }
    }

    public void Temizle()
    {
        _ornekler.Clear();
        _mesh.ClearSurfaces();
        Visible = false;
    }
}
