using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ProjectCommander.Content.Buffs;
using ProjectCommander.Content.Weapons;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.UI;

namespace ProjectCommander.Common
{
	// What the commander has told the party: which enemy to go for, and where the banner stands
	public class Orders : ModSystem
	{
		private const int DefaultSize = 14, SmallestSize = 4, LargestSize = 30; // tiles
		private const float MarkReach = 32f; // how far off an enemy a click still counts
		private const float ForgetRange = 100 * 16f;

		private static int size = DefaultSize;
		public static float AuraRadius => size * 16f;

		// While sizing, the scroll wheel changes the aura and leaves the hotbar alone
		public static bool Sizing { get; private set; }

		public static void ToggleSizing() {
			Sizing = !Sizing;
			SoundEngine.PlaySound(Sizing ? SoundID.MenuOpen : SoundID.MenuClose);
		}

		public static void Resize(int steps) {
			int wanted = Math.Clamp(size + steps, SmallestSize, LargestSize);
			if (wanted != size)
				SoundEngine.PlaySound(SoundID.MenuTick);
			size = wanted;
		}

		// The ground under the planted banner, or null while it is carried
		public static Vector2? Banner { get; private set; }

		// Unplanted, the aura is around whoever carries a banner, in hand or not
		public static bool Carried => Banner == null && !Main.LocalPlayer.dead && Owned != null;

		private static int lastHeld; // the banner type most recently in hand

		// The banner in hand, or else the one last held if still carried, or else any carried
		private static CommandBanner Owned {
			get {
				Player player = Main.LocalPlayer;
				if (player.HeldItem.ModItem is CommandBanner held)
					return held;

				CommandBanner found = null;
				for (int i = 0; i < 58; i++) {
					if (player.inventory[i].ModItem is CommandBanner banner) {
						if (banner.Type == lastHeld)
							return banner;
						found ??= banner;
					}
				}
				return found;
			}
		}

		private static int planted; // the item type of the banner in the ground

		// The banner whose aura is out, planted or held
		public static CommandBanner Flying =>
			Banner != null ? ModContent.GetModItem(planted) as CommandBanner
			: Carried ? Owned
			: null;

		public static Vector2 AuraCentre => Banner is Vector2 at ? at - new Vector2(0f, 24f) : Main.LocalPlayer.Center;

		private static int marked = -1;
		private static int markedType;

		public static NPC Marked {
			get {
				if (marked < 0)
					return null;

				NPC npc = Main.npc[marked];
				if (npc.active && npc.type == markedType && npc.CanBeChasedBy() && npc.Distance(Main.LocalPlayer.Center) < ForgetRange)
					return npc;

				marked = -1;
				return null;
			}
		}

		// Marks the enemy nearest the click. Clicking away from any clears the mark.
		public static void Mark(Vector2 at) {
			marked = -1;
			float best = float.MaxValue;
			foreach (NPC npc in Main.ActiveNPCs) {
				Rectangle area = npc.Hitbox;
				area.Inflate((int)MarkReach, (int)MarkReach);
				float distance = Vector2.DistanceSquared(npc.Center, at);
				if (npc.CanBeChasedBy() && area.Contains(at.ToPoint()) && distance < best) {
					best = distance;
					marked = npc.whoAmI;
					markedType = npc.type;
				}
			}
		}

		// Plants the banner at the player's feet, or takes it back and calls the party to them
		public static void ToggleBanner(Player player) {
			if (Banner != null) {
				Banner = null;
				foreach (int type in Roster.Party) {
					if (Roster.Serving(type) && Roster.Find(type) is NPC npc && npc.TryGetGlobalNPC(out PartyNPC ally))
						ally.CatchUp(npc, player.Bottom);
				}
				return;
			}

			int x = (int)(player.Center.X / 16f);
			for (int y = (int)(player.Bottom.Y / 16f); y < (int)(player.Bottom.Y / 16f) + 10; y++) {
				Tile tile = Main.tile[x, y];
				if (tile.HasUnactuatedTile && (Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType])) {
					Banner = new Vector2(player.Center.X, y * 16);
					planted = player.HeldItem.type;
					return;
				}
			}

			Main.NewText("There is no ground here to plant the banner in.", Color.Orange);
		}

		public override void ClearWorld() {
			Banner = null;
			marked = -1;
			size = DefaultSize;
			lastHeld = 0;
			Sizing = false;
		}

		public override void PostUpdatePlayers() {
			if (Main.LocalPlayer.HeldItem.ModItem is CommandBanner inHand)
				lastHeld = inHand.Type;

			// Putting the banner away ends sizing
			if (Sizing && (Main.LocalPlayer.dead || Main.LocalPlayer.HeldItem.ModItem is not CommandBanner))
				Sizing = false;

			if (Banner is not Vector2 at)
				return;

			Player player = Main.LocalPlayer;
			// It comes down if the commander falls or no longer has it
			if (player.dead || (!player.HasItem(planted) && Main.mouseItem.type != planted))
				Banner = null;
			else
				Lighting.AddLight(at - new Vector2(0f, 48f), 0.6f, 0.5f, 0.3f);
		}

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
			int mouseText = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
			if (mouseText >= 0)
				layers.Insert(mouseText, new LegacyGameInterfaceLayer("ProjectCommander: Aura Size", () => {
					if (Sizing)
						Utils.DrawBorderString(Main.spriteBatch, $"Sizing mode: {size} tiles\nScroll to resize\nLeft click to {(Banner == null ? "plant" : "take back")}", new Vector2(Main.mouseX + 18, Main.mouseY + 18), Color.Cyan);
					return true;
				}, InterfaceScaleType.UI));
		}

		public override void PostDrawTiles() {
			if (Flying is not CommandBanner banner)
				return;

			SpriteBatch batch = Main.spriteBatch;
			batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
				Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

			if (Banner is Vector2 at) {
				DrawAura(batch, at - new Vector2(0f, 24f));

				Texture2D texture = ModContent.Request<Texture2D>(banner.StandingTexture).Value;
				Color light = Lighting.GetColor((int)(at.X / 16f), (int)(at.Y / 16f) - 3);
				batch.Draw(texture, (at - Main.screenPosition).Floor(), null, light, 0f,
					new Vector2(CommandBanner.PoleX, texture.Height - 2), 1f, SpriteEffects.None, 0f);
			}
			// Around the commander it is only worth seeing with a party to command, or in hand
			else if (Main.LocalPlayer.HasBuff<InCommand>() || Main.LocalPlayer.HeldItem.ModItem is CommandBanner) {
				Player player = Main.LocalPlayer;
				DrawAura(batch, player.Center + new Vector2(0f, player.gfxOffY));
			}

			batch.End();
		}

		// A slowly turning dashed ring
		private static void DrawAura(SpriteBatch batch, Vector2 middle) {
			Vector2 center = middle - Main.screenPosition;
			int dashes = (int)(MathHelper.TwoPi * AuraRadius / 18f);
			for (int i = 0; i < dashes; i++) {
				float angle = MathHelper.TwoPi * i / dashes + Main.GlobalTimeWrappedHourly * 0.2f;
				batch.Draw(TextureAssets.MagicPixel.Value, center + angle.ToRotationVector2() * AuraRadius, new Rectangle(0, 0, 1, 1),
					(Sizing ? Color.Cyan : Color.Gold) * 0.6f, angle + MathHelper.PiOver2, new Vector2(0.5f), new Vector2(10f, 2f), SpriteEffects.None, 0f);
			}
		}
	}

	// The arrow over whichever enemy is marked
	public class MarkArrow : GlobalNPC
	{
		public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor) {
			if (Orders.Marked != npc)
				return;

			float bob = MathF.Sin(Main.GlobalTimeWrappedHourly * 6f) * 3f;
			var tip = new Vector2(npc.Center.X, npc.position.Y - 8f + bob + npc.gfxOffY) - screenPos;
			for (int row = 0; row < 8; row++) {
				var line = new Rectangle((int)tip.X - row - 1, (int)tip.Y - row * 2, row * 2 + 2, 2);
				spriteBatch.Draw(TextureAssets.MagicPixel.Value, line, new Rectangle(0, 0, 1, 1), row == 7 ? Color.DarkRed : Color.Red);
			}
		}
	}

	public class AuraScroll : ModPlayer
	{
		// Before the game turns the wheel into a change of hotbar slot
		public override void SetControls() {
			if (!Orders.Sizing || PlayerInput.ScrollWheelDelta == 0 || Main.playerInventory || Main.mapFullscreen)
				return;

			Orders.Resize(Math.Sign(PlayerInput.ScrollWheelDelta));
			PlayerInput.ScrollWheelDelta = 0;
		}
	}
}
