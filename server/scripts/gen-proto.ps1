# proto\game.proto değişince Go ve C# kodunu yeniden üretir.
# Gerekenler: protoc (https://github.com/protocolbuffers/protobuf/releases) PATH'te olmalı ve
#   go install google.golang.org/protobuf/cmd/protoc-gen-go@latest
$ErrorActionPreference = "Stop"
$server = Split-Path $PSScriptRoot -Parent
$root = Split-Path $server -Parent
Set-Location $server
protoc -I proto --go_out=. --go_opt=module=mmo proto/game.proto
protoc -I proto --csharp_out="$root\client-unity\Assets\Scripts\Net\Proto" proto/game.proto
Write-Host "Protobuf kodu üretildi." -ForegroundColor Green
