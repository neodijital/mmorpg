# Linux için (ileride). Windows'ta scripts/build.ps1 kullan.
.PHONY: build test proto run-login run-game bot
build:
	go vet ./... && go build -o bin/ ./cmd/...
test:
	go test ./...
proto:
	protoc -I proto --go_out=. --go_opt=module=mmo proto/game.proto
	protoc -I proto --csharp_out=../client-unity/Assets/Scripts/Net/Proto proto/game.proto
run-login: build
	./bin/loginserver -config config.yaml
run-game: build
	./bin/gameserver -config config.yaml
bot: build
	./bin/bot -n 100
