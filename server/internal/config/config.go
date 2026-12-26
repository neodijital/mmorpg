// Package config, sunucuların YAML ayar dosyasını okur.
package config

import (
	"fmt"
	"os"
	"time"

	"gopkg.in/yaml.v3"
)

type Config struct {
	Database DatabaseConfig `yaml:"database"`
	Redis    RedisConfig    `yaml:"redis"`
	Login    LoginConfig    `yaml:"login"`
	Game     GameConfig     `yaml:"game"`
	// Google Play satın almaları (internal/magaza). Anahtar dosyası yoksa mağaza kapalıdır.
	GooglePlay GooglePlayConfig `yaml:"google_play"`
	// MinClientVersion: bundan eski istemciler reddedilir (0 = kontrol yok).
	MinClientVersion int32 `yaml:"min_client_version"`
}

type DatabaseConfig struct {
	// Örnek: postgres://mmo:sifre@127.0.0.1:5432/mmo?sslmode=disable
	URL      string `yaml:"url"`
	MaxConns int32  `yaml:"max_conns"`
}

type GooglePlayConfig struct {
	// KeyFile: Google Cloud servis hesabının JSON dosyası. Gizlidir, depoya konmaz.
	KeyFile string `yaml:"key_file"`
	Package string `yaml:"package"`
}

type RedisConfig struct {
	Addr     string `yaml:"addr"`
	Password string `yaml:"password"`
	DB       int    `yaml:"db"`
}

type LoginConfig struct {
	Listen        string `yaml:"listen"`
	MaxCharacters int    `yaml:"max_characters"`
	// Oyun sunucusunun istemciye bildirilecek dış adresi (VPS'in genel IP'si / alan adı).
	GamePublicHost string   `yaml:"game_public_host"`
	GamePublicPort int32    `yaml:"game_public_port"`
	WorldTokenTTL  Duration `yaml:"world_token_ttl"`
	// Bir IP'den dakikada izin verilen başarısız giriş denemesi.
	MaxFailedLoginsPerMinute int `yaml:"max_failed_logins_per_minute"`
	// Bir IP'den saatte açılabilecek hesap sayısı (0 = sınırsız; bot testlerinde 0 yap).
	MaxRegistrationsPerHour int `yaml:"max_registrations_per_hour"`
	// Bir adresten aynı anda açık bağlantı ve toplam bağlantı sınırı (0 = sınırsız; netx.Listener).
	MaxConnsPerIP int `yaml:"max_connections_per_ip"`
	MaxConns      int `yaml:"max_connections"`
	// Telefonların indireceği APK'ların klasörü (login portundan HTTP ile sunulur: /surum, /indir).
	UpdateDir string `yaml:"update_dir"`
	// Resmî sitenin https ters vekili (Plesk/IIS) için yerel adresi (login/web.go); "" kapatır.
	WebListen string `yaml:"web_listen"`
	// Yeni karakterin doğduğu yer.
	StartMapID int32   `yaml:"start_map_id"`
	StartX     float32 `yaml:"start_x"`
	StartZ     float32 `yaml:"start_z"`
	StartYaw   float32 `yaml:"-"` // ilk baktığı yön: genel.yaml'dan hesaplanır (gamedata.CityPos)
}

type GameConfig struct {
	Listen     string `yaml:"listen"`
	TickRate   int    `yaml:"tick_rate"`
	MaxPlayers int    `yaml:"max_players"`
	// Bir adresten aynı anda açık bağlantı (0 = sınırsız; netx.Listener). Toplam sınır max_players'tan hesaplanır.
	MaxConnsPerIP int      `yaml:"max_connections_per_ip"`
	MapID         int32    `yaml:"map_id"`
	MapMinX       float32  `yaml:"map_min_x"`
	MapMinZ       float32  `yaml:"map_min_z"`
	MapMaxX       float32  `yaml:"map_max_x"`
	MapMaxZ       float32  `yaml:"map_max_z"`
	AOICellSize   float32  `yaml:"aoi_cell_size"`
	MoveSpeed     float32  `yaml:"move_speed"`
	ResumeGrace   Duration `yaml:"resume_grace"`
	SaveInterval  Duration `yaml:"save_interval"`
	IdleTimeout   Duration `yaml:"idle_timeout"`
	// Bağlantı başına saniyede izin verilen paket sayısı.
	MaxPacketsPerSecond int `yaml:"max_packets_per_second"`
	// İki sohbet mesajı arasındaki asgari süre.
	ChatCooldown Duration `yaml:"chat_cooldown"`
	// Pprof/metrik için yerel HTTP adresi; boşsa kapalı. Sadece 127.0.0.1 kullan.
	DebugListen string `yaml:"debug_listen"`
	// Oyun verisi klasörü (sınıflar, canavarlar, eşyalar...). Göreli ise çalışma klasörüne göre.
	DataDir string `yaml:"data_dir"`
	// Telefonlardan gelen performans özetleri bu süreden eskiyse silinir (perf.go). Varsayılan 168h (1 hafta).
	PerfRetention Duration `yaml:"perf_retention"`
}

// Duration, YAML'da "30s", "5m" gibi yazılabilen süre.
type Duration struct{ time.Duration }

func (d *Duration) UnmarshalYAML(n *yaml.Node) error {
	v, err := time.ParseDuration(n.Value)
	if err != nil {
		return fmt.Errorf("geçersiz süre %q: %w", n.Value, err)
	}
	d.Duration = v
	return nil
}

func Default() Config {
	return Config{
		Database: DatabaseConfig{
			URL:      "postgres://mmo:mmo@127.0.0.1:5432/mmo?sslmode=disable",
			MaxConns: 20,
		},
		Redis:      RedisConfig{Addr: "127.0.0.1:6379"},
		GooglePlay: GooglePlayConfig{Package: "com.neodijital.mmorpg"},
		Login: LoginConfig{
			Listen:                   "0.0.0.0:7000",
			UpdateDir:                "guncelleme",
			WebListen:                "127.0.0.1:7080",
			MaxCharacters:            3,
			GamePublicHost:           "127.0.0.1",
			GamePublicPort:           7100,
			WorldTokenTTL:            Duration{60 * time.Second},
			MaxFailedLoginsPerMinute: 10,
			MaxRegistrationsPerHour:  20,
			MaxConnsPerIP:            100,
			MaxConns:                 4000,
			StartMapID:               1,
			StartX:                   560,
			StartZ:                   640,
		},
		Game: GameConfig{
			Listen:              "0.0.0.0:7100",
			TickRate:            10,
			MaxPlayers:          3000,
			MapID:               1,
			MapMinX:             0,
			MapMinZ:             0,
			MapMaxX:             1024,
			MapMaxZ:             1024,
			AOICellSize:         32,
			MoveSpeed:           6,
			ResumeGrace:         Duration{30 * time.Second},
			SaveInterval:        Duration{60 * time.Second},
			PerfRetention:       Duration{7 * 24 * time.Hour},
			IdleTimeout:         Duration{45 * time.Second},
			MaxPacketsPerSecond: 50,
			MaxConnsPerIP:       200,
			ChatCooldown:        Duration{700 * time.Millisecond},
			DebugListen:         "127.0.0.1:7199",
			DataDir:             "data",
		},
	}
}

// Load dosyayı okur; dosyada olmayan alanlar varsayılan değerde kalır.
func Load(path string) (Config, error) {
	cfg := Default()
	b, err := os.ReadFile(path)
	if err != nil {
		return cfg, fmt.Errorf("ayar dosyası okunamadı: %w", err)
	}
	if err := yaml.Unmarshal(b, &cfg); err != nil {
		return cfg, fmt.Errorf("ayar dosyası hatalı: %w", err)
	}
	if v := os.Getenv("MMO_DATABASE_URL"); v != "" {
		cfg.Database.URL = v
	}
	if v := os.Getenv("MMO_REDIS_ADDR"); v != "" {
		cfg.Redis.Addr = v
	}
	if v := os.Getenv("MMO_REDIS_PASSWORD"); v != "" {
		cfg.Redis.Password = v
	}
	if cfg.Game.TickRate < 1 || cfg.Game.TickRate > 60 {
		return cfg, fmt.Errorf("game.tick_rate 1..60 arasında olmalı")
	}
	if cfg.Game.AOICellSize <= 0 {
		return cfg, fmt.Errorf("game.aoi_cell_size sıfırdan büyük olmalı")
	}
	return cfg, nil
}
