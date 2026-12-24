package login

// Küçük güncelleme: iki sürümün APK'sında dosyaların çoğu aynıdır (dokular, modeller). Telefon, kendi kurulu
// APK'sında olan parçaları oradan kopyalar, yalnız değişenleri /indir'den parça parça (Range) alır ve yeni APK'yı
// bayt bayt aynısı olacak şekilde birleştirir (istemci: Net/ApkIndir.cs).
//
//   GET /fark/<dosya> → APK'nın dökümü (gzip). İçi, küçük uçlu (little endian):
//     "FRK1" | sha256 (32) | boyut int64 | kayıt sayısı uint32
//     her kayıt: ad uzunluğu uint16, ad | crc32 uint32 | sıkıştırma uint16 | verinin yeri int64 | verinin boyu int64
//     sonra: kayıtların verisi DIŞINDA kalan bütün baytlar, sırayla (zip başlıkları, imza, dizin)

import (
	"archive/zip"
	"bytes"
	"compress/gzip"
	"crypto/sha256"
	"encoding/binary"
	"errors"
	"io"
	"net/http"
	"os"
	"path/filepath"
	"sort"
	"sync"
	"time"

	"mmo/internal/apk"
)

// farkCache, en son istenen APK'nın dökümü: hesaplamak bütün dosyayı okumak demektir, sürüm başına bir kez yapılır.
type farkCache struct {
	mu   sync.Mutex
	file string
	size int64
	mod  time.Time
	data []byte
}

// get, dosyanın dökümünü verir; dosya değişmediyse bellektekini.
func (c *farkCache) get(file string) ([]byte, time.Time, error) {
	c.mu.Lock()
	defer c.mu.Unlock()
	fi, err := os.Stat(file)
	if err != nil {
		return nil, time.Time{}, err
	}
	if c.data != nil && c.file == file && c.size == fi.Size() && c.mod.Equal(fi.ModTime()) {
		return c.data, c.mod, nil
	}
	data, err := apkDokumu(file)
	if err != nil {
		return nil, time.Time{}, err
	}
	c.file, c.size, c.mod, c.data = file, fi.Size(), fi.ModTime(), data
	return data, c.mod, nil
}

func apkDokumu(file string) ([]byte, error) {
	f, err := os.Open(file)
	if err != nil {
		return nil, err
	}
	defer f.Close()
	h := sha256.New()
	size, err := io.Copy(h, f)
	if err != nil {
		return nil, err
	}
	z, err := zip.NewReader(f, size)
	if err != nil {
		return nil, err
	}
	type kayit struct {
		f   *zip.File
		off int64
	}
	var ks []kayit
	for _, e := range z.File {
		off, err := e.DataOffset()
		if err != nil {
			return nil, err
		}
		if e.CompressedSize64 > 0 {
			ks = append(ks, kayit{e, off})
		}
	}
	sort.Slice(ks, func(i, j int) bool { return ks[i].off < ks[j].off })

	var out bytes.Buffer
	gz := gzip.NewWriter(&out)
	le := binary.LittleEndian
	b := append([]byte("FRK1"), h.Sum(nil)...)
	b = le.AppendUint64(b, uint64(size))
	b = le.AppendUint32(b, uint32(len(ks)))
	for _, k := range ks {
		b = le.AppendUint16(b, uint16(len(k.f.Name)))
		b = append(b, k.f.Name...)
		b = le.AppendUint32(b, k.f.CRC32)
		b = le.AppendUint16(b, k.f.Method)
		b = le.AppendUint64(b, uint64(k.off))
		b = le.AppendUint64(b, k.f.CompressedSize64)
	}
	if _, err := gz.Write(b); err != nil {
		return nil, err
	}
	pos := int64(0)
	ara := func(son int64) error {
		if son < pos {
			return errors.New("zip kayıtları iç içe")
		}
		_, err := io.Copy(gz, io.NewSectionReader(f, pos, son-pos))
		return err
	}
	for _, k := range ks {
		if err := ara(k.off); err != nil {
			return nil, err
		}
		pos = k.off + int64(k.f.CompressedSize64)
	}
	if err := ara(size); err != nil {
		return nil, err
	}
	if err := gz.Close(); err != nil {
		return nil, err
	}
	return out.Bytes(), nil
}

func (s *Server) serveFark(w http.ResponseWriter, r *http.Request) {
	name := filepath.Base(r.URL.Path)
	if !apk.AdGecerli(name) {
		http.NotFound(w, r)
		return
	}
	// Yalnız en yeni sürümün dökümü verilir: hesaplamak yüzlerce MB okumaktır ve bellekte tek döküm durur; eski ve
	// yeni sürümü dönüşümlü isteyen biri sunucuyu sürekli disk okutmaya zorlayabilirdi.
	if son, ok := apk.Latest(s.cfg.Login.UpdateDir); !ok || filepath.Base(son.File) != name {
		http.NotFound(w, r)
		return
	}
	data, mod, err := s.fark.get(filepath.Join(s.cfg.Login.UpdateDir, name))
	if err != nil {
		http.NotFound(w, r) // telefon bütün dosyayı indirir
		return
	}
	w.Header().Set("Content-Type", "application/octet-stream")
	http.ServeContent(w, r, "", mod, bytes.NewReader(data))
}
