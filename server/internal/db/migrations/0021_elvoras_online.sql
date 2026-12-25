-- Oyunun adı Elvoras Online oldu (Yavuz, 26.12.2026): yazılmış haberlerin ve postaların göndereni. Hikâyedeki Elvoras (ülkenin adı) aynı kalır.
UPDATE news SET author = 'Elvoras Online Ekibi' WHERE author = 'Elvoras Ekibi';
UPDATE mail SET sender_name = 'Elvoras Online Ekibi' WHERE sender_id IS NULL AND sender_name = 'Elvoras Ekibi';
