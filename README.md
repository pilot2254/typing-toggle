# typing-toggle
the most useless application i ever made

shows you as typing in a discord channel until you stop it

![showcase](showcase.gif)

```
TypingToggle <channelid>
TypingToggle all
TypingToggle stop
TypingToggle forget
```

- it asks for your token on the first run and saves it encrypted in `%LOCALAPPDATA%\TypingToggle`
- `forget` deletes the saved token
- `all` starts every channel in `channels.txt`. keep it to 8 or less, with more the indicator flickers because of discord's rate limit
- `stop` stops everything, ctrl+c stops just that terminal
- the indicator goes away within about 10 seconds after stopping
- discord doesn't allow automating user accounts, so you can get banned for this

## channels.txt

put it next to the exe, one channel id per line. anything after `#` is ignored

```
123456789012345678 # friends
234567890123456789 # general
```

## build

the exe ends up in `build`

```
dotnet test
dotnet publish TypingToggle -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:DebugType=none
```
