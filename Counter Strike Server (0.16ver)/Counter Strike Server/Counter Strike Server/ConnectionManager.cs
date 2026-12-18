// SPDX-License-Identifier: MIT
//
// Copyright (c) 2021-2022, Fewnity - Grégory Machefer
//
// This file is part of the server of Counter Strike Nintendo DS Multiplayer Edition (CS:DS)

using System;
using System.Net;
using System.Threading;
using System.Net.Sockets;
using System.Collections.Generic;

namespace Counter_Strike_Server
{
    /// <summary>
    /// Used to manage connections (allow new clients)
    /// </summary>
    static class ConnectionManager
    {
        //Server
        public static TcpListener server;
        public static int totalConnection = 0;

        //Clients informations
        public static List<Client> allClients = new();


        public static List<string> bannedIps = new();
        public static List<string> bannedMac = new();

        public static List<string> connectedIps = new();
        public static List<int> connectionCount = new();


        /// <summary>
        /// Start the server (to call once)
        /// </summary>
        public static void StartServer()
        {
            //Set server Ip
            string ServerIp = "";

            //Get the server ip (only shown to the user, the server listens on all networks)
            ServerIp = GetServerIp();

            //Create server
            //Listen on all networks: works on Wi-Fi and mobile data, and
            //doesn't break when the phone changes network
            int serverPort = 6003;
            server = new TcpListener(IPAddress.Any, serverPort);

            //int serverPort = 1080; //Android port
            //server = new TcpListener(IPAddress.Parse("192.168.43.1"), serverPort);//For android (change the ip)

            //Start server
            server.Start();

            //Send the positions 20 times per second
            PositionTicker.Start();

            //Server bots
            BotManager.Start();

            //Start UDP (positions), same port number
            try
            {
                UdpManager.Start(serverPort);
            }
            catch (Exception e)
            {
                UserInterfaceManager.PrintError($"UDP not available, positions use TCP ({e.Message})");
            }

            //Start thread for party timer system
            Thread TimerThread = new (new ThreadStart(PartyManager.PartyTimerTick));
            TimerThread.Start();

            //Start thread to send ping requests to players
            Thread PingThread = new (new ThreadStart(NetworkDataManager.Ping));
            PingThread.Start();

            //Start thread to send ping requests to players
            Thread PhysicsThread = new (new ThreadStart(PhysicsManager.CheckPhysics));
            PhysicsThread.Start();

            //Start thread to check for incoming client data
            Thread ReadThread = new (new ThreadStart(NetworkDataManager.CheckForClientData));
            ReadThread.Start();

            //Start thread to send the data of the clients
            Thread SendThread = new (new ThreadStart(NetworkSender.Run));
            SendThread.IsBackground = true;
            SendThread.Start();

            //Start thread to check for incoming new client
            Thread CheckForClientThread = new (new ThreadStart(CheckForNewClient));
            CheckForClientThread.Start();

            UserInterfaceManager.PrintFirstMessage(ServerIp, serverPort);

            //Read input
            while (true)
            {
                try
                {
                    UserInterfaceManager.ReadConsole();
                }
                catch (Exception e)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"Command error : {e.Message}");
                    Console.ForegroundColor = ConsoleColor.White;
                }
            }
        }

        /// <summary>
        /// Find the local ip of the server (for the message at start).
        /// Doesn't crash if there is no internet (Wi-Fi without internet on Android)
        /// </summary>
        static string GetServerIp()
        {
            //Address of the network used to go to the internet
            try
            {
                using Socket socket = new(AddressFamily.InterNetwork, SocketType.Dgram, 0);
                socket.Connect("8.8.8.8", 65530);
                if (socket.LocalEndPoint is IPEndPoint endPoint && !endPoint.Address.Equals(IPAddress.Any))
                    return endPoint.Address.ToString();
            }
            catch (Exception)
            {
            }

            //No internet: take the address of a local network (Wi-Fi first)
            try
            {
                string found = "";
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up)
                        continue;
                    foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (addr.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(addr.Address))
                            continue;
                        if (ni.Name.StartsWith("wlan"))
                            return addr.Address.ToString();
                        if (found == "")
                            found = addr.Address.ToString();
                    }
                }
                if (found != "")
                    return found;
            }
            catch (Exception)
            {
            }

            UserInterfaceManager.PrintError("Can't find the server ip, look at the Wi-Fi settings of the phone (the server still works)");
            return "0.0.0.0";
        }

        /// <summary>
        /// Thread to check new client who want to join the server
        /// </summary>
        public static void CheckForNewClient()
        {
            while (true)
            {
                //Wait for a incoming client and accept it
                TcpClient client;
                try
                {
                    client = server.AcceptTcpClient();
                }
                catch (SocketException e)
                {
                    //The network changed or the listener broke (seen on Android):
                    //restart the listener instead of crashing the server
                    UserInterfaceManager.PrintError($"Accept error ({e.SocketErrorCode}), restarting the listener");
                    Thread.Sleep(1000);
                    try
                    {
                        server.Stop();
                        server.Start();
                    }
                    catch (Exception e2)
                    {
                        UserInterfaceManager.PrintError($"Listener restart failed ({e2.Message})");
                    }
                    continue;
                }

                // Send small packets immediately (no Nagle's algorithm)
                client.NoDelay = true;
                // If a client doesn't read its data for 3 seconds, sending
                // fails and the client is removed (instead of blocking the
                // thread that sends data)
                // (6 s: 3 before, too short for a server in an emulator)
                client.SendTimeout = 6000;

                //NetworkDataManager.PrintMessage($"COUNT {totalConnection}");
                //Get client connections
                Client NewClient = new()
                // Party NewParty = new()
                {
                    currentClientTcp = client,
                    currentClientStream = client.GetStream()
                };

                int ClientCount = allClients.Count;
                //Get client ip
                try
                {
                    NewClient.ip = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
                    if (string.IsNullOrWhiteSpace(NewClient.ip) || NewClient.ip == "null")
                    {
                        NewClient.communicator.SendError(NetworkDataManager.ErrorType.Null);
                        throw new Exception("Ip empty");
                    }
                    if (Settings.serverStatus == ServerStatus.MAINTENANCE)
                    {
                        NewClient.communicator.SendError(NetworkDataManager.ErrorType.ServerStopped);
                        throw new Exception("Server in maintenance");
                    }
                    if (ClientCount >= Settings.maxConnection)
                    {
                        NewClient.communicator.SendError(NetworkDataManager.ErrorType.ServerFull);
                        throw new Exception("Max connection count reached");
                    }
                    if (bannedIps.Contains(NewClient.ip))
                    {
                        NewClient.communicator.SendError(NetworkDataManager.ErrorType.Ban);
                        throw new Exception("A banned client tried to connect");
                    }

                    //Check how many connections this ip has on the server to block the client to reduce a DDOS effect
                    if (!connectedIps.Contains(NewClient.ip))
                    {
                        connectionCount.Add(1);
                        connectedIps.Add(NewClient.ip);
                    }
                    else
                    {
                        int connectionCountIndex = connectedIps.IndexOf(NewClient.ip);
                        connectionCount[connectionCountIndex]++;

                        //Reject the connection if there are too many connections
                        if (connectionCount[connectionCountIndex] >= 15)
                        {
                            NewClient.communicator.SendError(NetworkDataManager.ErrorType.ServerFull);
                            throw new Exception("Max connection count on this IP reached");
                        }
                    }
                }
                catch (Exception)
                {
                    NewClient.RemoveClient(true);
                    //NetworkDataManager.PrintError($"{e.Message}\n{e.StackTrace.Replace("in ", "\nin ")}");
                    continue;
                }

                NewClient.id = NewClientId();
                //Init inventory
                NewClient.inventory.allSlots[0] = Inventory.KNIFE_ID;

                for (int i = 0; i < 2; i++)
                {
                    NewClient.inventory.AllAmmoMagazine[i] = new Inventory.AmmoMagazine();
                }

                for (int i = 1; i < Inventory.INVENTORY_SIZE; i++)
                    NewClient.inventory.allSlots[i] = -1;

                //Add client to clients list
                allClients.Add(NewClient);

                NewClient.sentKey = Security.GetBaseKey();
                Call.Create($"KEY;{NewClient.sentKey}", NewClient);
                UdpManager.Register(NewClient);

                UserInterfaceManager.PrintMessage($"A client connected, Id : {NewClient.id}, Clients count : {ClientCount + 1}");
            }
        }
        /// <summary>
        /// New player id (clients and bots)
        /// </summary>
        public static int NewClientId()
        {
            int id = Interlocked.Increment(ref totalConnection) - 1;
            if (id >= int.MaxValue - 2)
                Interlocked.Exchange(ref totalConnection, 0);
            return id;
        }

        /// <summary>
        /// Ask all players to reconnect after the disconnection (map change)
        /// </summary>
        public static void SendReconnect()
        {
            lock (allClients)
            {
                foreach (Client client in allClients)
                    Call.Create("RECONNECT", client);
            }
            //Time to send the message before the disconnection
            Thread.Sleep(500);
        }

        public static void KickAll()
        {
            for (int KickPlayerIndex = 0; KickPlayerIndex < allClients.Count; KickPlayerIndex++)
            {
                Call.Create("ENDGAME", allClients[KickPlayerIndex]);
                allClients[KickPlayerIndex].RemoveClient(false);
                KickPlayerIndex--;
            }
            
        }
        public static void VoiceWorn()
        {
            for (int PlayerIndex = 0; PlayerIndex < allClients.Count; PlayerIndex++)
            {
                Call.Create("CHANGMAP", allClients[PlayerIndex]);
            }
            
        }
    }
}
