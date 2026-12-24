// Oyun kuralları ve ceza sırası: kayıt ekranı (Kuralları oku) ve Ayarlar → Destek ve kurallar aynı metni gösterir.
// GM'in verdiği cezalar (sunucu: internal/game/report.go) bu sıraya uymalı; değişirse metni de değiştir.

public static class Kurallar
{
    public const string Metin =
        "1. Küfür, hakaret, tehdit, taciz ve ayrımcılık yasaktır.\n" +
        "2. Hile programı, oyunu senin yerine oynayan yazılım ve oyun hatasından kazanç sağlamak yasaktır.\n" +
        "3. Dolandırıcılık ve hesap, eşya ya da Gold'u gerçek parayla alıp satmak yasaktır.\n" +
        "4. Sohbette, postada ve tabelada reklam, site adresi ve telefon numarası paylaşılamaz.\n" +
        "5. Karakter ve klan adında küfür ve yetkili taklidi olamaz.";

    public const string Cezalar =
        "Sohbet kuralları: önce 1 saat, sonra 1 gün, sonra 7 gün sohbet kapanır.\n" +
        "Hile ve dolandırıcılık: hesap önce 7 gün, tekrarında uzun süreli kapanır.\n" +
        "Şikâyet tek başına ceza getirmez, her şikâyete bir yetkili bakar. Ceza alırsan sebebini ve bitiş tarihini görürsün, " +
        "itiraz edebilirsin. Şifreni kimse senden istemez, kimseye söyleme.";
}
