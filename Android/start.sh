#!/data/data/com.termux/files/usr/bin/bash
# Counter Strike DS server: copies the newest build from Download and runs it in Ubuntu
SRC=/sdcard/Download/cs_ds/Serv/publish_arm64

termux-wake-lock
proot-distro login ubuntu -- bash -c "
  if [ ! -d '$SRC' ]; then echo 'Folder not found: $SRC'; exit 1; fi
  mkdir -p ~/csserver
  cp -ru '$SRC'/. ~/csserver/
  cd ~/csserver
  chmod +x 'Counter Strike Server'
  ./'Counter Strike Server'
"
termux-wake-unlock
