# Counter Strike Nintendo DS Server
 
This Visual Studio C# project is the Counter Strike Nintendo DS server for [CSDS](https://github.com/IncApuddle/Counter-Strike-Nintendo-DS), to allow Nintendo DS players to play with each other.

This is a restructured server of the original csds server code.

## How to compile :

### For Windows :
- Install [Visual Studio](https://visualstudio.microsoft.com/fr/downloads/)
- Compile from **Visual Studio**

### For Linux :
- Install [Mono](https://www.mono-project.com/)
- Run the **make.bat** in the project folder

### For Android :
- Install the .NET 8 SDK if you don’t have it yet.
-In the server folder, run:
(dotnet publish -c Release -r linux-arm64 --self-contained true -o publish_arm64)
- Copy the `publish_arm64` folder to your phone—for example, into the "Downloads" folder.

Note : To avoid coding collisions, path finding..., there is an Unity project to export code : https://github.com/IncApuddle/Counter-Strike-DS-Unity-Project-NewMaps-

## How to use :
- Open the **6003** port of your computer and your router (TCP and UDP)

### On Windows :
- Launch **Counter Strike Server.exe**
- Set your own restart system if the server crashs

### On Linux :
- Install [Tmux](https://doc.ubuntu-fr.org/tmux) if not installed (apt install tmux)
- Set paths in **cs.server.service** and **start_cs_server.sh**
- Put the **cs.server.service** file in **/etc/sustemd/system/**
- Put the **start_cs_server.sh** in the server executable directory
- Execute **"systemctl daemon-reload"**, **"systemctl enable cs.server"** and **"systemctl start cs.server"**
- To access to the server console, write **"tmux attach-session -t cs_server"**
- To quit the console without stoping the server : Ctrl + b then d
  
### On Android :
- Install Termux from F-Droid or GitHub. The version on Google Play is outdated and no longer receives updates.
- In Termux:
- 1) termux-setup-storage
  2) pkg update && pkg upgrade -y
  3) pkg install -y proot-distro
  4) proot-distro install ubuntu
- Then put files from Android to the build folder at Download/cs_ds/Serv/publish_arm64;<br/>
the start.sh file at Download/cs_ds/Serv/.
- cp /sdcard/Download/cs_ds/Serv/start.sh ~ && chmod +x ~/start.sh
- And to start the server each time you need to type: ./start.sh

Note : The used ip is automatically found by the server and showed in the console.

### Commands :
Command example : "status maintenance"
- **"help"** to have the commands list
- **"stop"** to stop the server
- **"disable/enable [param]"** to disable or enable a setting param list : **logging/security/console**
- **"status [param]"** to set the server status param list : **online/maintenance or 0/1**

### Settings :
- **Logging** : Log every errors in the cs_log/cs_log.txt file in the executable folder
- **Security** : If enabled, the server blocks unofficials game builds
- **Console** : Print all sent and receivied data in the console

## Server status web page :
- Set the Counter Strike Server IP in the index.php  at line 20
- Put the cs_status folder in your server ex : [Wamp](https://www.wampserver.com/) or [Lamp](https://doc.ubuntu-fr.org/lamp)
- Install the websocket support to your server

## Todo :
- [x] Add bots
- [x] Add new modes
- [ ] Improve stability
- [x] Improve performance
