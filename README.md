# typing-toggle
the most useless application i ever made

shows you as typing in a discord channel until you stop it

![showcase](showcase.gif)

```
TypingToggle <channelid>
TypingToggle stop
TypingToggle forget
```

- it asks for your token on the first run and saves it encrypted in `%LOCALAPPDATA%\TypingToggle`
- `forget` deletes the saved token
- `stop` stops every running channel, ctrl+c stops just that one
- run it again in another terminal for more channels
- the indicator goes away within about 10 seconds after stopping
- discord doesn't allow automating user accounts, so you can get banned for this

## build

the exe ends up in `build`

```
dotnet test
dotnet publish TypingToggle -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=none
```
