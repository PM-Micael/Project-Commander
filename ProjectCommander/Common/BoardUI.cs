using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace ProjectCommander.Common
{
	// The Command Board's window: everyone this world has had, and who is in the party
	public class BoardUI : ModSystem
	{
		private const int ColumnWidth = 380;
		private const int RowHeight = 48;
		private const int PerColumn = 10;

		private static Point? board; // the one being used, while the window is open

		public static void Toggle(Point at) {
			if (Main.netMode != NetmodeID.SinglePlayer) {
				Main.NewText("The Command Board only works in single player for now.", Color.Orange);
				return;
			}

			bool open = board != at;
			board = open ? at : null;
			if (open) {
				Main.playerInventory = false;
				Main.LocalPlayer.SetTalkNPC(-1);
				Main.LocalPlayer.chest = -1;
			}
			SoundEngine.PlaySound(open ? SoundID.MenuOpen : SoundID.MenuClose);
		}

		public override void ClearWorld() => board = null;

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
			int mouseText = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
			if (mouseText >= 0)
				layers.Insert(mouseText, new LegacyGameInterfaceLayer("ProjectCommander: Command Board", Draw, InterfaceScaleType.UI));
		}

		private static bool Draw() {
			if (board is not Point at)
				return true;

			Player player = Main.LocalPlayer;
			// Closed by walking away, or by opening the inventory, which Escape does
			if (Main.playerInventory || player.dead || Vector2.Distance(player.Center, at.ToVector2() * 16f) > 10 * 16f) {
				board = null;
				return true;
			}

			int columns = Math.Max(1, (Roster.Known.Count + PerColumn - 1) / PerColumn);
			int rows = Math.Clamp(Roster.Known.Count, 1, PerColumn);
			var panel = new Rectangle(0, 0, columns * ColumnWidth + 20, rows * RowHeight + 60);
			panel.X = (Main.screenWidth - panel.Width) / 2;
			panel.Y = Math.Max(20, (Main.screenHeight - panel.Height) / 3);

			Fill(panel, Color.Black * 0.7f);
			Fill(new Rectangle(panel.X + 3, panel.Y + 3, panel.Width - 6, panel.Height - 6), new Color(35, 40, 85));
			if (panel.Contains(Main.mouseX, Main.mouseY))
				player.mouseInterface = true;

			Text($"Command Board    Party {Math.Min(Roster.Party.Count, Roster.Slots)}/{Roster.Slots}", panel.X + 14, panel.Y + 14, Color.Gold);
			if (Button(new Rectangle(panel.Right - 42, panel.Y + 10, 30, 30), "X"))
				board = null;

			if (Roster.Known.Count == 0)
				Text("Nobody has moved in yet", panel.X + 14, panel.Y + 62, Color.Gray);

			for (int i = 0; i < Roster.Known.Count; i++) {
				Ally ally = Roster.Known[i];
				int x = panel.X + 10 + i / PerColumn * ColumnWidth;
				int y = panel.Y + 50 + i % PerColumn * RowHeight;

				int head = NPC.TypeToDefaultHeadIndex(ally.Type);
				if (head >= 0) {
					var texture = TextureAssets.NpcHead[head].Value;
					Main.spriteBatch.Draw(texture, new Vector2(x + 22, y + 22), null, Color.White, 0f, texture.Size() / 2f, 1.2f, 0, 0f);
				}

				bool member = Roster.Party.Contains(ally.Type);
				NPC npc = Roster.Find(ally.Type);
				string kind = Lang.GetNPCNameValue(ally.Type);
				Text(ally.Name == "" ? kind : $"{ally.Name} the {kind}", x + 48, y + 4, Color.White, 0.85f);
				bool waiting = member && !Roster.Serving(ally.Type);
				Text(waiting ? "Waiting for a slot" : npc == null ? (member ? $"Back in {Roster.SecondsLeft(ally.Type)}s" : "Dead") : member ? $"In party  {npc.life}/{npc.lifeMax}" : "At home", x + 48, y + 24,
					waiting ? Color.Orange : npc == null ? Color.Salmon : member ? Color.LightGreen : Color.LightGray, 0.75f);

				string label = member ? "Dismiss" : Roster.Party.Count >= Roster.Slots ? "Swap In" : "Recruit";
				if (Button(new Rectangle(x + ColumnWidth - 112, y + 7, 100, 32), label)) {
					if (member)
						Roster.Party.Remove(ally.Type);
					else
						Roster.Add(ally.Type, at);
				}
			}

			return true;
		}

		private static bool Button(Rectangle area, string label) {
			bool hovered = area.Contains(Main.mouseX, Main.mouseY);
			Fill(area, Color.Black * 0.6f);
			Fill(new Rectangle(area.X + 2, area.Y + 2, area.Width - 4, area.Height - 4), hovered ? new Color(90, 110, 200) : new Color(50, 60, 120));

			Vector2 size = FontAssets.MouseText.Value.MeasureString(label) * 0.85f;
			Text(label, area.Center.X - (int)size.X / 2, area.Y + (area.Height - 20) / 2 + 1, Color.White, 0.85f);

			if (!hovered || !Main.mouseLeft || !Main.mouseLeftRelease)
				return false;

			Main.mouseLeftRelease = false;
			SoundEngine.PlaySound(SoundID.MenuTick);
			return true;
		}

		private static void Text(string text, int x, int y, Color color, float scale = 1f) =>
			Utils.DrawBorderString(Main.spriteBatch, text, new Vector2(x, y), color, scale);

		private static void Fill(Rectangle area, Color color) =>
			Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, new Rectangle(0, 0, 1, 1), color);
	}
}
