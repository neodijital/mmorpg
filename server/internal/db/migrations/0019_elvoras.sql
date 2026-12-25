-- Oyunun adı Diyarlar'dan Elvoras'a değişti (Yavuz, 25.12.2026): yazılmış haberler, postalar ve bekleyen işler.
UPDATE news SET author = replace(author, 'Diyarlar', 'Elvoras'), title = replace(title, 'Diyarlar', 'Elvoras'),
    summary = replace(summary, 'Diyarlar', 'Elvoras'), body = replace(body, 'Diyarlar', 'Elvoras');
UPDATE mail SET sender_name = 'Elvoras Ekibi' WHERE sender_id IS NULL AND sender_name = 'Diyarlar Ekibi';
