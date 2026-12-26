using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace ProjectCommander.Common
{
	// A town NPC this world has had, alive or not
	public class Ally
	{
		public int Type;
		public string Name = "";
		public bool Homeless = true;
		public Point Home;
		public int Variation;
	}

	public class Roster : ModSystem
	{
		public static readonly List<Ally> Known = new();
		public static readonly List<int> Party = new(); // NPC types, longest serving first
		private static Point? board; // where those without a room come back

		public const int ReviveCost = 10; // Valor
		private const int DeathTime = 10 * 60;
		private static readonly Dictionary<int, int> returning = new(); // ticks left for the fallen, by type

		public static int SecondsLeft(int type) => (returning.GetValueOrDefault(type, DeathTime) + 59) / 60;

		// Brings a fallen party member back at once, to the commander or their planted banner
		public static bool Revive(int type) {
			if (!Serving(type) || Find(type) != null || Known.Find(a => a.Type == type) is not Ally ally)
				return false;

			if (Spawn(ally) is not NPC npc)
				return false;

			returning.Remove(type);
			npc.Bottom = Orders.Banner ?? Main.LocalPlayer.Bottom;
			return true;
		}

		public static int Slots => Main.LocalPlayer.GetModPlayer<CommanderPlayer>().PartySlots;

		// Those there is a slot for. Any beyond that, after taking the uniform off, wait as normal NPCs.
		public static bool Serving(int type) {
			int place = Party.IndexOf(type);
			return place >= 0 && place < Slots;
		}

		public static bool CanJoin(NPC npc) =>
			npc.townNPC && npc.type != NPCID.OldMan && npc.type != NPCID.TravellingMerchant && !NPCID.Sets.IsTownPet[npc.type];

		public static NPC Find(int type) => Main.npc.Take(Main.maxNPCs).FirstOrDefault(npc => npc.active && npc.type == type);

		public static void Add(int type, Point from) {
			if (Party.Contains(type))
				return;

			// With no room left, whoever has been along longest makes way
			while (Party.Count >= Slots && Party.Count > 0)
				Party.RemoveAt(0);

			Party.Add(type);
			board = from;

			if (Main.LocalPlayer.talkNPC >= 0 && Main.npc[Main.LocalPlayer.talkNPC].type == type)
				Main.LocalPlayer.SetTalkNPC(-1);
		}

		public override void PostUpdateNPCs() {
			if (Main.netMode != NetmodeID.SinglePlayer)
				return;

			foreach (NPC npc in Main.ActiveNPCs) {
				if (!CanJoin(npc))
					continue;

				Ally ally = Known.Find(a => a.Type == npc.type);
				if (ally == null)
					Known.Add(ally = new Ally { Type = npc.type });

				ally.Name = npc.GivenName;
				ally.Homeless = npc.homeless;
				ally.Home = new Point(npc.homeTileX, npc.homeTileY);
				ally.Variation = npc.townNpcVariationIndex;
				returning.Remove(npc.type);
			}

			// A party member who is missing, dead or otherwise, is back after a short wait, day or night
			foreach (int type in Party.Take(Slots)) {
				if (Find(type) != null || Known.Find(a => a.Type == type) is not Ally ally)
					continue;

				int left = returning.GetValueOrDefault(type, DeathTime + 1) - 1;
				returning[type] = left;
				if (left <= 0 && Spawn(ally) != null)
					returning.Remove(type);
			}
		}

		private static NPC Spawn(Ally ally) {
			Point at = !ally.Homeless ? ally.Home : board ?? new Point(Main.spawnTileX, Main.spawnTileY);
			int index = NPC.NewNPC(new EntitySource_Misc("PartyReturn"), at.X * 16 + 8, at.Y * 16 + (ally.Homeless && board != null ? 16 : 0), ally.Type);
			if (index >= Main.maxNPCs)
				return null;

			NPC npc = Main.npc[index];
			npc.GivenName = ally.Name;
			npc.townNpcVariationIndex = ally.Variation;
			npc.homeless = ally.Homeless;
			npc.homeTileX = ally.Homeless ? at.X : ally.Home.X;
			npc.homeTileY = ally.Homeless ? at.Y : ally.Home.Y;
			npc.netUpdate = true;
			Main.NewText($"{npc.GivenOrTypeName} is back.", Color.LightGreen);
			return npc;
		}

		public override void ClearWorld() {
			Known.Clear();
			Party.Clear();
			returning.Clear();
			board = null;
		}

		// Modded NPCs get a different number each session, so they are saved by name
		public override void SaveWorldData(TagCompound tag) {
			tag["allies"] = Known.Select(ally => new TagCompound {
				["npc"] = NPCID.Search.GetName(ally.Type),
				["name"] = ally.Name,
				["homeless"] = ally.Homeless,
				["x"] = ally.Home.X,
				["y"] = ally.Home.Y,
				["variation"] = ally.Variation,
			}).ToList();
			tag["party"] = Party.Select(type => NPCID.Search.GetName(type)).ToList();

			if (board is Point at) {
				tag["boardX"] = at.X;
				tag["boardY"] = at.Y;
			}
		}

		public override void LoadWorldData(TagCompound tag) {
			foreach (TagCompound saved in tag.GetList<TagCompound>("allies")) {
				if (NPCID.Search.TryGetId(saved.GetString("npc"), out int type)) {
					Known.Add(new Ally {
						Type = type,
						Name = saved.GetString("name"),
						Homeless = saved.GetBool("homeless"),
						Home = new Point(saved.GetInt("x"), saved.GetInt("y")),
						Variation = saved.GetInt("variation"),
					});
				}
			}

			foreach (string name in tag.GetList<string>("party")) {
				if (NPCID.Search.TryGetId(name, out int type))
					Party.Add(type);
			}

			if (tag.ContainsKey("boardX"))
				board = new Point(tag.GetInt("boardX"), tag.GetInt("boardY"));
		}
	}
}
