// Büyü elementleri (server/data/yetenekler.yaml → element: alev | buz | yildirim) ve renkleri. Hasar sayıları
// (WorldView/FloatingText) ve element efektleri (ElementFx.cs) bu renkleri kullanır.
//   Ateş turuncu (#FF7A1A), buz camgöbeği (#5FE3FF), yıldırım mor-beyaz (#B48CFF, beyaz çekirdek).

using Godot;

public enum Elem { Yok, Alev, Buz, Yildirim }

public static class Element
{
    public static readonly Color Alev = new(1f, 0.478f, 0.102f);      // #FF7A1A
    public static readonly Color Buz = new(0.373f, 0.890f, 1f);       // #5FE3FF
    public static readonly Color Yildirim = new(0.706f, 0.549f, 1f);  // #B48CFF
    public static readonly Color Cekirdek = new(1f, 1f, 1f);          // yıldırımın beyaz çekirdeği

    public static Elem Parse(string s) => s switch
    {
        "alev" => Elem.Alev,
        "buz" => Elem.Buz,
        "yildirim" => Elem.Yildirim,
        _ => Elem.Yok,
    };

    /// Skill'in elementi (sunucunun GameData'sından; yetenekler.yaml).
    public static Elem OfSkill(string skillId) =>
        string.IsNullOrEmpty(skillId) ? Elem.Yok : Parse(GameDB.Skill(skillId)?.Element);

    public static Color Renk(Elem e) => e switch
    {
        Elem.Alev => Alev,
        Elem.Buz => Buz,
        Elem.Yildirim => Yildirim,
        _ => Colors.White,
    };
}
