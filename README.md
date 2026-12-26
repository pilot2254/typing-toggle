# typing-toggle
the most useless application i ever made

shows you as typing in a discord channel until you stop it

```
TypingToggle <token> <channelid>
TypingToggle stop
```

- `stop` stops every running channel, ctrl+c stops just that one
- run it again in another terminal for more channels
- the indicator goes away within about 10 seconds after stopping
- the token isn't saved, but your shell may keep it in its history
- discord doesn't allow automating user accounts, so you can get banned for this

## build

```
dotnet test
dotnet publish TypingToggle -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=none
```
