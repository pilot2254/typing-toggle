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
- the indicator goes away within about 5 seconds after stopping

## getting your token

**browser:** open discord, press `F12`, paste this into the console, then type a letter in any chat. it copies the token to your clipboard

```js
(() => {
  const original = XMLHttpRequest.prototype.setRequestHeader;
  XMLHttpRequest.prototype.setRequestHeader = function (name, value) {
    if (name.toLowerCase() === "authorization" && value) {
      XMLHttpRequest.prototype.setRequestHeader = original;
      navigator.clipboard.writeText(value).then(
        () => console.log("token copied"),
        () => console.log("couldnt copy. run it again and then click into discord first")
      );
    }
    return original.apply(this, arguments);
  };
  console.log("now click into a discord chat and type a letter");
})();
```

**vesktop / vencord:** press `Ctrl+Shift+I` and paste this into the console. it shows the token there

```js
Vencord.Webpack.findByProps("getToken").getToken()
```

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
