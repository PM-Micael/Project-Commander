using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace ProjectCommander.Common
{
	// An upright bar left of the health and map, filling from the bottom
	public class ValorMeter : ModSystem
	{
		private const int FromRight = 344; // clear of the hearts and the map's frame
		private const int Top = 40;
		private const int Width = 22;
		private const int Height = 180;

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
			int mouseText = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
			if (mouseText >= 0)
				layers.Insert(mouseText, new LegacyGameInterfaceLayer("ProjectCommander: Valor Meter", Draw, InterfaceScaleType.UI));
		}

		private static bool Draw() {
			// Only of any use with a party
			if (Roster.Party.Count == 0)
				return true;

			CommanderPlayer commander = Main.LocalPlayer.GetModPlayer<CommanderPlayer>();
			var frame = new Rectangle(Main.screenWidth - FromRight, Top, Width, Height);
			var inside = new Rectangle(frame.X + 3, frame.Y + 3, frame.Width - 6, frame.Height - 6);
			int filled = inside.Height * commander.Valor / commander.MaxValor;

			Fill(frame, Color.Black * 0.8f);
			Fill(new Rectangle(frame.X + 1, frame.Y + 1, frame.Width - 2, frame.Height - 2), new Color(160, 128, 56));
			Fill(inside, new Color(40, 34, 30));

			// Flashes red when there is not enough left for a revive
			Color colour = commander.Valor >= Roster.ReviveCost ? new Color(236, 194, 68)
				: Color.Lerp(new Color(150, 40, 36), new Color(240, 90, 70), 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * 6f));
			var level = new Rectangle(inside.X, inside.Bottom - filled, inside.Width, filled);
			Fill(level, colour);
			Fill(new Rectangle(level.X, level.Y, 4, level.Height), Color.White * 0.25f);

			string amount = commander.Valor.ToString();
			Vector2 size = FontAssets.MouseText.Value.MeasureString(amount) * 0.85f;
			Utils.DrawBorderString(Main.spriteBatch, amount, new Vector2(frame.Center.X - size.X / 2f, frame.Bottom + 4), Color.White, 0.85f);

			if (frame.Contains(Main.mouseX, Main.mouseY))
				Main.instance.MouseText($"Valor: {commander.Valor}/{commander.MaxValor}");

			return true;
		}

		private static void Fill(Rectangle area, Color color) =>
			Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, area, new Rectangle(0, 0, 1, 1), color);
	}
}
