// SPDX-License-Identifier: MIT
//
// Copyright (c) 2021-2022, Fewnity - Grégory Machefer
//
// This file is part of the server of Counter Strike Nintendo DS Multiplayer Edition (CS:DS)

using System;
using System.Collections.Generic;

namespace Counter_Strike_Server
{
    //Do not make int hole like 0,1,3,4
    public enum ServerStatus
    {
        ONLINE = 0,
        MAINTENANCE = 1,
    };

    public class Settings
    {
        /// <summary>
        /// Check if the server is running on Linux
        /// </summary>
        public static void ReadOsInfo()
        {
            Type t = Type.GetType("Mono.Runtime");
            if (t != null)
                isOnLinux = true;
            else
                isOnLinux = false;
        }

        public const int ServerStatusCount = 2;
        public const int serverRefreshRate = 33; // Default : 33
        public const int maxConnection = 1000; // Default 1000
        // Seconds without answer to the pings before removing a client.
        // 10 before: a server in an emulator (Winlator) can stop a few
        // seconds.
        public const int TimeOutSeconds = 20;
        public const string SERVER_VERSION = "1.1.0";
        public static bool isOnLinux = false;
        // Enable this improve the security to avoid custom csds builds,
        // But you need to create your own csds build if you want to host you own server
        public static bool ENABLE_SECURITY_KEY = false;
        public static bool ENABLE_CONSOLE_PRINT = false;
        public static bool ENABLE_LOGGING = true;
        // Anti speed hack (emulator fast forward). Can kick players by error
        // on a slow server (Winlator on Android: the server stops a few
        // seconds, then the positions come all at once). Console: "disable
        // speedhack".
        public static bool ENABLE_SPEEDHACK_CHECK = true;
        public static ServerStatus serverStatus = ServerStatus.ONLINE;
        public static int botFillTo = 6; // Parties are filled with bots up to this number of players (0 = no bots), console: bot_fill
        public const int maxPlayerPerParty = 10;// 5 vs 5 (the game supports 10 players: MaxPlayer in main.h)
        public static List<string> GAME_VERSIONS = new() { "1.1.2" };
    }
}
