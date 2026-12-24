package game

import (
	"math"

	"mmo/internal/pb"
)

// packedMovesMinClient: WorldUpdate.packed_moves'u okuyan en eski istemci (Settings.ClientVersion).
const packedMovesMinClient = 14

// Yön bir tam turda bu kadar adım (0,35 derece).
const yawSteps = 1024

// packMove, varlığın hareketini sıkışık listeye ekler. Binekli oyuncu ve sıkışık biçime sığmayan konum false döner:
// o hareket EntityMove olarak gönderilir.
func packMove(u *pb.WorldUpdate, e *Entity) bool {
	if e.Mount != "" || !(e.X >= 0 && e.X < 1e6 && e.Z >= 0 && e.Z < 1e6) || !finite(e.Yaw) {
		return false
	}
	m := u.PackedMoves
	if m == nil {
		m = &pb.PackedMoves{}
		u.PackedMoves = m
	}
	yaw := uint32(int64(math.Round(float64(e.Yaw)/360*yawSteps))&(yawSteps-1)) << 1
	if e.Moving {
		yaw |= 1
	}
	m.EntityIds = append(m.EntityIds, e.ID)
	m.Xs = append(m.Xs, uint32(math.Round(float64(e.X)*100)))
	m.Zs = append(m.Zs, uint32(math.Round(float64(e.Z)*100)))
	m.Yaws = append(m.Yaws, yaw)
	return true
}
