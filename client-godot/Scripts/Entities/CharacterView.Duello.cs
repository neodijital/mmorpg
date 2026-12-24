// Düello Sezonu'nun ortak skill'leri (0.205.0): altı skill bütün sınıflara aynı gelir, bu yüzden sunucuda klibi yazılı
// değildir. Her sınıf bunları kendi hareketiyle yapar; efektler de benzer sınıf skill'inden gelir. Yalnız görseldir.

using Mmo.Net.Proto;

public partial class CharacterView
{
    /// Düello skill'inin bu sınıftaki klibi; düello skill'i değilse null.
    static string DuelloKlibi(string kod, CharacterClass sinif, bool yay)
    {
        if (!kod.StartsWith("duello_")) return null;
        bool vurus = kod is "duello_vurus" or "duello_atilis" or "duello_sersemletme" or "duello_ani_hasar";
        if (yay && vurus) return "yay_atis";
        return (sinif, kod) switch
        {
            (CharacterClass.ClassWarrior, "duello_vurus") => "guclu_darbe",
            (CharacterClass.ClassWarrior, "duello_atilis") => "atilim",
            (CharacterClass.ClassWarrior, "duello_sersemletme") => "sersemletme",
            (CharacterClass.ClassWarrior, "duello_kalkan") => "blok",
            (CharacterClass.ClassWarrior, "duello_iyilestirme") => "guclenme",
            (CharacterClass.ClassWarrior, "duello_ani_hasar") => "kahraman_vurusu",
            (CharacterClass.ClassRogue, "duello_vurus") => "bicak",
            (CharacterClass.ClassRogue, "duello_ani_hasar") => "olum",
            (CharacterClass.ClassRogue, "duello_kalkan" or "duello_iyilestirme") => "comelme",
            (CharacterClass.ClassRogue, _) => "kesik",
            (CharacterClass.ClassMage, "duello_kalkan" or "duello_iyilestirme") => "kalkan",
            (CharacterClass.ClassMage, "duello_vurus" or "duello_atilis") => "tek_el",
            (CharacterClass.ClassMage, _) => "iki_el",
            (CharacterClass.ClassPriest, "duello_kalkan") => "dua",
            (CharacterClass.ClassPriest, "duello_iyilestirme") => "sifa",
            (CharacterClass.ClassPriest, "duello_vurus") => "savurma",
            (CharacterClass.ClassPriest, _) => "darbe",
            _ => null,
        };
    }

    /// Efekti ve hareketi aynı olan sınıf skill'i (düello skill'i değilse kod'un kendisi).
    public static string DuelloEsi(string kod) => kod switch
    {
        "duello_atilis" => "atilim",
        "duello_sersemletme" => "sersemletme_darbesi",
        "duello_ani_hasar" => "olum_darbesi",
        "duello_kalkan" => "kalkan_durusu",
        _ => kod,
    };
}
