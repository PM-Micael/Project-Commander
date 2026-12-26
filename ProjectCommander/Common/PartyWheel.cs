using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using ProjectCommander.Content.Items;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace ProjectCommander.Common
{
	// The ring of party members that the whistle brings up. Picking a fallen one revives them.
	public class PartyWheel : ModSystem
	{
		private const float Radius = 90f;
		private const float EntryRadius = 30f;

		private static bool open;
		private static bool ready; // the click that opened it has been let go, so it can't also pick

		public static void Toggle() {
			if (open) {
				Close();
				return;
			}

			open = true;
			ready = false;
			SoundEngine.PlaySound(SoundID.MenuOpen);
		}

		private static void Close() {
			open = false;
			SoundEngine.PlaySound(SoundID.MenuClose);
		}

		public override void ClearWorld() => open = false;

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
			int mouseText = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
			if (mouseText >= 0)
				layers.Insert(mouseText, new LegacyGameInterfaceLayer("ProjectCommander: Party Wheel", Draw, InterfaceScaleType.UI));
		}

		private static bool Draw() {
			if (!open)
				return true;

			var center = new Vector2(Main.screenWidth, Main.screenHeight) / 2f;
			ready |= !Main.mouseLeft;

			Player player = Main.LocalPlayer;
			if (player.dead || Main.playerInventory || player.HeldItem.ModItem is not CommandWhistle || (Main.mouseRight && Main.mouseRightRelease)) {
				Close();
				return true;
			}

			var mouse = new Vector2(Main.mouseX, Main.mouseY);
			// Clicks on the wheel are its own; one outside it uses the whistle again, which closes it
			if (Vector2.Distance(mouse, center) < Radius + EntryRadius)
				player.mouseInterface = true;

			CommanderPlayer commander = player.GetModPlayer<CommanderPlayer>();
			Disc(center, 40f, Color.Black * 0.7f);
			Centred("Valor", center - new Vector2(0f, 11f), Color.Gold, 0.8f);
			Centred($"{commander.Valor}/{commander.MaxValor}", center + new Vector2(0f, 9f), Color.White, 0.9f);

			List<int> party = Roster.Party.Take(Roster.Slots).ToList();
			if (party.Count == 0)
				Centred("Nobody in your party", center - new Vector2(0f, Radius), Color.Gray, 0.9f);

			for (int i = 0; i < party.Count; i++) {
				int type = party[i];
				Vector2 at = center + (MathHelper.TwoPi * i / party.Count - MathHelper.PiOver2).ToRotationVector2() * Radius;
				NPC npc = Roster.Find(type);
				bool hovered = Vector2.Distance(mouse, at) < EntryRadius;

				Disc(at, EntryRadius + 2f, hovered ? Color.Gold : Color.Black * 0.8f);
				Disc(at, EntryRadius, npc == null ? new Color(90, 35, 35) : new Color(50, 60, 120));

				int head = NPC.TypeToDefaultHeadIndex(type);
				if (head >= 0) {
					var texture = TextureAssets.NpcHead[head].Value;
					Main.spriteBatch.Draw(texture, at, null, npc == null ? Color.Gray * 0.6f : Color.White, 0f, texture.Size() / 2f, 1.3f, 0, 0f);
				}

				string name = Lang.GetNPCNameValue(type);
				if (npc == null) {
					int seconds = Roster.SecondsLeft(type);
					Centred(seconds.ToString(), at, Color.White, 1.3f);
					Centred("Fallen", at + new Vector2(0f, EntryRadius + 12f), Color.Salmon, 0.75f);
				}
				else {
					Centred($"{npc.life}/{npc.lifeMax}", at + new Vector2(0f, EntryRadius + 12f), Color.LightGreen, 0.75f);
				}

				if (!hovered)
					continue;

				Main.instance.MouseText(npc == null ? $"{name}: revive for {Roster.ReviveCost} Valor" : name);
				if (npc == null && ready && Main.mouseLeft && Main.mouseLeftRelease) {
					Main.mouseLeftRelease = false;
					Revive(commander, type);
				}
			}

			return true;
		}

		private static void Revive(CommanderPlayer commander, int type) {
			if (commander.Valor < Roster.ReviveCost) {
				Main.NewText("Not enough Valor.", Color.Orange);
				return;
			}

			if (Roster.Revive(type)) {
				commander.Valor -= Roster.ReviveCost;
				SoundEngine.PlaySound(SoundID.Item4);
			}
		}

		private static void Centred(string text, Vector2 at, Color color, float scale) {
			Vector2 size = FontAssets.MouseText.Value.MeasureString(text) * scale;
			Utils.DrawBorderString(Main.spriteBatch, text, at - new Vector2(size.X / 2f, size.Y / 2f - 3f), color, scale);
		}

		private static void Disc(Vector2 center, float radius, Color color) {
			for (int y = (int)-radius; y <= (int)radius; y++) {
				int half = (int)MathF.Sqrt(radius * radius - y * y);
				Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)center.X - half, (int)center.Y + y, half * 2 + 1, 1),
					new Rectangle(0, 0, 1, 1), color);
			}
		}
	}
}
