package login

import (
	"archive/zip"
	"bytes"
	"compress/gzip"
	"crypto/sha256"
	"encoding/binary"
	"io"
	"os"
	"path/filepath"
	"strings"
	"testing"
)

// Döküm: kayıtların verisi + aradaki baytlar yan yana konunca dosyanın aynısı çıkmalı.
func TestApkDokumu(t *testing.T) {
	var apk bytes.Buffer
	z := zip.NewWriter(&apk)
	for i, icerik := range []string{"doku verisi", strings.Repeat("model ", 500), ""} {
		m := zip.Store
		if i == 1 {
			m = zip.Deflate
		}
		w, err := z.CreateHeader(&zip.FileHeader{Name: string(rune('a'+i)) + ".bin", Method: m})
		if err != nil {
			t.Fatal(err)
		}
		io.WriteString(w, icerik)
	}
	z.Close()
	file := filepath.Join(t.TempDir(), "x.apk")
	if err := os.WriteFile(file, apk.Bytes(), 0o644); err != nil {
		t.Fatal(err)
	}
	var c farkCache
	d, _, err := c.get(file)
	if err != nil {
		t.Fatal(err)
	}
	gz, err := gzip.NewReader(bytes.NewReader(d))
	if err != nil {
		t.Fatal(err)
	}
	b, err := io.ReadAll(gz)
	if err != nil {
		t.Fatal(err)
	}
	le := binary.LittleEndian
	sum := sha256.Sum256(apk.Bytes())
	if string(b[:4]) != "FRK1" || !bytes.Equal(b[4:36], sum[:]) || int(le.Uint64(b[36:])) != apk.Len() {
		t.Fatal("başlık yanlış")
	}
	n := int(le.Uint32(b[44:]))
	if n != 2 {
		t.Fatalf("boş dosya sayılmaz, 2 kayıt olmalı: %d", n)
	}
	b = b[48:]
	type kayit struct{ off, boy int }
	var ks []kayit
	for range n {
		b = b[2+int(le.Uint16(b))+4+2:]
		ks = append(ks, kayit{int(le.Uint64(b)), int(le.Uint64(b[8:]))})
		b = b[16:]
	}
	var yeni []byte
	for _, k := range ks {
		ara := k.off - len(yeni)
		yeni = append(yeni, b[:ara]...)
		b = b[ara:]
		yeni = append(yeni, apk.Bytes()[k.off:k.off+k.boy]...)
	}
	yeni = append(yeni, b...)
	if !bytes.Equal(yeni, apk.Bytes()) {
		t.Fatal("birleştirilen dosya aynı değil")
	}
	if d2, _, _ := c.get(file); &d2[0] != &d[0] {
		t.Error("değişmeyen dosya yeniden hesaplanmamalı")
	}
}
