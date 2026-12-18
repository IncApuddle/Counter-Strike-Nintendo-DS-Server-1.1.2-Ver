// SPDX-License-Identifier: MIT
//
// Copyright (c) 2026, Counter-Strike DS contributors
//
// Hostage rescue (maps of type HOSTAGE, Competitive and Casual), like the game
// (source/party/hostage.c) and like Counter-Strike 2:
// - the hostages wait at the bomb sites, there is no bomb
// - a counter-terrorist holds the Defuse button near a hostage (2 s, the game
//   checks it), the game asks the server (HOSTAGEPICK;index), the server
//   checks and gives the hostage to the player
// - the carrier dies (or leaves): the hostage stays where he was
// - a hostage brought into the rescue zone: the counter-terrorists win
// - the time is over: the terrorists win (PartyManager)
//
// Messages sent to the games:
//   HOSTAGE;index;state;carrierId;x;y;z   State of a hostage (positions * 4096,
//                                         carrierId: -1 if not carried)
//   TEXT;4                                The hostage is rescued

using System;
using System.Collections.Generic;

namespace Counter_Strike_Server
{
    public class Hostage
    {
        public const int WAITING = 0; // On the floor
        public const int CARRIED = 1; // Carried by a counter-terrorist
        public const int RESCUED = 2; // In the rescue zone

        public int state = WAITING;
        public Client carrier;
        public float x, y, z; // y: like the players (center of the body)
        public int angle;
    }

    public partial class Party
    {
        // Distance between the player and the hostage to pick it up (a bit more
        // than the game: 1.6, the positions are a bit late)
        private const float HOSTAGE_PICK_DISTANCE = 2.5f;
        // Bots: from their waypoint (a dropped hostage may be a bit far from it)
        public const float HOSTAGE_BOT_PICK_DISTANCE = 3.0f;
        private const float HOSTAGE_PICK_HEIGHT = 2.0f;

        public readonly List<Hostage> hostages = new();
        // Used by the position tick, the bots and the requests of the clients
        private readonly object hostagesLock = new();

        /// <summary>
        /// Hostage rules active: hostage map, Competitive or Casual, game started
        /// </summary>
        public bool IsHostageGame()
        {
            if (MapManager.GetMapType(mapId) != MapType.HOSTAGE || !partyStarted || partyMode.respawnMode)
                return false;
            int mode = ModeIndex;
            return mode == MODE_COMPETITIVE || mode == MODE_CASUAL;
        }

        private MapData MapDataOfParty()
        {
            int index = (int)mapId;
            if (index < 0 || index >= MapManager.allMaps.Count)
                return null;
            return MapManager.allMaps[index];
        }

        /// <summary>
        /// The hostages are back at their places (start of the game, new round)
        /// </summary>
        public void ResetHostages()
        {
            lock (hostagesLock)
            {
                hostages.Clear();
                MapData map = MapDataOfParty();
                if (map == null || map.mapType != MapType.HOSTAGE)
                    return;

                for (int i = 0; i < map.hostageSpawns.Count; i++)
                {
                    Hostage hostage = new();
                    hostage.x = map.hostageSpawns[i].x;
                    hostage.y = map.hostageSpawns[i].y;
                    hostage.z = map.hostageSpawns[i].z;
                    hostage.angle = i < map.hostageAngles.Count ? map.hostageAngles[i] : 0;
                    hostages.Add(hostage);
                    SendHostage(i, allConnectedClients);
                }
            }
        }

        /// <summary>
        /// Hostage carried by a client (-1: none)
        /// </summary>
        public int HostageCarriedBy(Client client)
        {
            lock (hostagesLock)
            {
                for (int i = 0; i < hostages.Count; i++)
                    if (hostages[i].state == Hostage.CARRIED && hostages[i].carrier == client)
                        return i;
            }
            return -1;
        }

        /// <summary>
        /// Can this client take this hostage now?
        /// </summary>
        private bool CanPickHostage(Client client, int index, float distance)
        {
            if (!IsHostageGame() || roundState != RoundState.PLAYING)
                return false;
            if (client == null || client.isDead || client.removed || client.party != this || client.team != TeamEnum.COUNTERTERRORISTS)
                return false;
            if (index < 0 || index >= hostages.Count || hostages[index].state != Hostage.WAITING)
                return false;
            for (int i = 0; i < hostages.Count; i++)
                if (hostages[i].state == Hostage.CARRIED && hostages[i].carrier == client)
                    return false; // One hostage per player

            Hostage hostage = hostages[index];
            float dx = client.position.x / 4096f - hostage.x;
            float dy = client.position.y / 4096f - hostage.y;
            float dz = client.position.z / 4096f - hostage.z;
            return dx * dx + dz * dz <= distance * distance && MathF.Abs(dy) <= HOSTAGE_PICK_HEIGHT;
        }

        private void CarryHostage(int index, Client client)
        {
            Hostage hostage = hostages[index];
            hostage.state = Hostage.CARRIED;
            hostage.carrier = client;
            SendHostage(index, allConnectedClients);
        }

        /// <summary>
        /// A player picked up a hostage (HOSTAGEPICK;index request)
        /// </summary>
        public void RequestHostagePickup(Client client, string indexText)
        {
            if (!int.TryParse(indexText, out int index))
                return;
            lock (hostagesLock)
            {
                if (CanPickHostage(client, index, HOSTAGE_PICK_DISTANCE))
                    CarryHostage(index, client);
            }
        }

        /// <summary>
        /// Can a bot start to pick up this hostage? (it stops 2 s before)
        /// </summary>
        public bool CanBotPickHostage(Client bot, int index)
        {
            lock (hostagesLock)
            {
                return CanPickHostage(bot, index, HOSTAGE_BOT_PICK_DISTANCE);
            }
        }

        /// <summary>
        /// A bot picked up a hostage (after 2 s)
        /// </summary>
        public bool BotPickHostage(Client bot, int index)
        {
            lock (hostagesLock)
            {
                if (!CanPickHostage(bot, index, HOSTAGE_BOT_PICK_DISTANCE))
                    return false;
                CarryHostage(index, bot);
                return true;
            }
        }

        /// <summary>
        /// Copy of the state of a hostage (bots)
        /// </summary>
        public bool GetHostage(int index, out int state, out float x, out float y, out float z)
        {
            lock (hostagesLock)
            {
                state = -1;
                x = y = z = 0;
                if (index < 0 || index >= hostages.Count)
                    return false;
                state = hostages[index].state;
                x = hostages[index].x;
                y = hostages[index].y;
                z = hostages[index].z;
                return true;
            }
        }

        /// <summary>
        /// Carrier of a hostage (null: not carried)
        /// </summary>
        public Client GetHostageCarrier(int index)
        {
            lock (hostagesLock)
            {
                if (index < 0 || index >= hostages.Count || hostages[index].state != Hostage.CARRIED)
                    return null;
                return hostages[index].carrier;
            }
        }

        public int HostageCount()
        {
            lock (hostagesLock)
            {
                return hostages.Count;
            }
        }

        /// <summary>
        /// Center of the rescue zone (bots)
        /// </summary>
        public bool GetRescueZoneCenter(out float x, out float y, out float z)
        {
            MapData map = MapDataOfParty();
            x = y = z = 0;
            if (map == null || map.mapType != MapType.HOSTAGE)
                return false;
            x = (map.rescueXMin + map.rescueXMax) / 2;
            y = (map.rescueYMin + map.rescueYMax) / 2;
            z = (map.rescueZMin + map.rescueZMax) / 2;
            return true;
        }

        private void DropHostage(int index)
        {
            Hostage hostage = hostages[index];
            Client carrier = hostage.carrier;
            if (carrier != null)
            {
                hostage.x = carrier.position.x / 4096f;
                hostage.y = carrier.position.y / 4096f;
                hostage.z = carrier.position.z / 4096f;
                hostage.angle = carrier.angle;
            }
            hostage.state = Hostage.WAITING;
            hostage.carrier = null;
            SendHostage(index, allConnectedClients);
        }

        /// <summary>
        /// A player died: his hostage stays where he died
        /// </summary>
        public void DropHostageOnDeath(Client client)
        {
            lock (hostagesLock)
            {
                for (int i = 0; i < hostages.Count; i++)
                    if (hostages[i].state == Hostage.CARRIED && hostages[i].carrier == client)
                        DropHostage(i);
            }
        }

        /// <summary>
        /// Position tick (20 per second): carrier gone, rescue
        /// </summary>
        public void UpdateHostages()
        {
            int rescued = -1;
            lock (hostagesLock)
            {
                if (hostages.Count == 0)
                    return;

                MapData map = MapDataOfParty();
                for (int i = 0; i < hostages.Count; i++)
                {
                    Hostage hostage = hostages[i];
                    if (hostage.state != Hostage.CARRIED)
                        continue;

                    Client carrier = hostage.carrier;
                    if (carrier == null || carrier.isDead || carrier.removed || carrier.party != this || carrier.team != TeamEnum.COUNTERTERRORISTS)
                    {
                        DropHostage(i);
                        continue;
                    }

                    if (roundState != RoundState.PLAYING || map == null || !IsHostageGame())
                        continue;

                    float x = carrier.position.x / 4096f, y = carrier.position.y / 4096f, z = carrier.position.z / 4096f;
                    if (x >= map.rescueXMin && x <= map.rescueXMax && y >= map.rescueYMin && y <= map.rescueYMax &&
                        z >= map.rescueZMin && z <= map.rescueZMax)
                    {
                        hostage.state = Hostage.RESCUED;
                        hostage.carrier = null;
                        SendHostage(i, allConnectedClients);
                        rescued = i;
                        break;
                    }
                }
            }

            if (rescued != -1)
                OnHostageRescued();
        }

        /// <summary>
        /// A hostage is rescued: the counter-terrorists win the round (like the
        /// defuse of the bomb)
        /// </summary>
        private void OnHostageRescued()
        {
            if (roundState != RoundState.PLAYING)
                return;

            counterScore++;

            if (loseCountCounterTerrorists > 0)
                loseCountCounterTerrorists--;

            if (loseCountTerrorists < 4)
                loseCountTerrorists++;

            communicator.SendText(PartyManager.TextEnum.HOSTAGE_RESCUED);

            //Send score to all clients
            communicator.SendScore();

            //Add money to the teams
            AddMoneyTo(partyMode.winTheRoundBombMoney, TeamEnum.COUNTERTERRORISTS);
            AddMoneyTo(partyMode.loseTheRoundMoney + partyMode.loseIncrease * loseCountTerrorists, TeamEnum.TERRORISTS);

            //Set round to finished round state
            partyTimer = partyMode.endRoundWaitingTime;
            roundState = RoundState.END_ROUND;
            CheckAfterRound();
        }

        private void SendHostage(int index, List<Client> clients)
        {
            Call.Create(GetHostageRequest(index), clients);
        }

        private string GetHostageRequest(int index)
        {
            Hostage hostage = hostages[index];
            int carrierId = hostage.state == Hostage.CARRIED && hostage.carrier != null ? hostage.carrier.id : -1;
            return $"HOSTAGE;{index};{hostage.state};{carrierId};{(int)(hostage.x * 4096)};{(int)(hostage.y * 4096)};{(int)(hostage.z * 4096)}";
        }

        /// <summary>
        /// Send the hostages to a client who joins the party
        /// </summary>
        public void SendHostagesTo(Client client)
        {
            lock (hostagesLock)
            {
                for (int i = 0; i < hostages.Count; i++)
                    Call.Create(GetHostageRequest(i), client);
            }
        }
    }
}
