package game

import "expvar"

// Stats, http://127.0.0.1:7199/debug/vars adresinden izlenebilen sayaçlar.
type Stats struct {
	Players     *expvar.Int
	TickMicros  *expvar.Int
	Corrections *expvar.Int
	Resumes     *expvar.Int
	Chats       *expvar.Int
	Connections *expvar.Int
}

func NewStats() *Stats {
	return &Stats{
		Players:     expvar.NewInt("players"),
		TickMicros:  expvar.NewInt("tick_micros"),
		Corrections: expvar.NewInt("move_corrections"),
		Resumes:     expvar.NewInt("resumes"),
		Chats:       expvar.NewInt("chats"),
		Connections: expvar.NewInt("connections"),
	}
}
