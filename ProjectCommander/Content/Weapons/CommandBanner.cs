using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ProjectCommander.Common;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Weapons
{
	// A banner: left click uses its ability, for Valor. Right click turns sizing mode on or off, where
	// left click plants it or takes it back and the scroll wheel sizes its aura.
	// Each kind can strengthen the party members standing inside.
	public abstract class CommandBanner : CommanderWeapon
	{
		public const int PoleX = 3; // of the pole in the full-size picture

		public string StandingTexture => Texture + "Standing";
		public virtual float AuraDamage => 0f; // added to the party's damage, 0.25 being a quarter more
		public virtual int AuraDefense => 0;
		public virtual int AbilityCost => 10; // Valor

		public override void SetDefaults() {
			base.SetDefaults();
			Item.noUseGraphic = true; // the banner is drawn by hand, whether carried or planted
			Item.UseSound = SoundID.Item1;
		}

		protected override void Primary(Player player) {
			if (Orders.Sizing) {
				Orders.ToggleBanner(player);
				return;
			}

			CommanderPlayer commander = player.GetModPlayer<CommanderPlayer>();
			if (commander.Valor < AbilityCost)
				Main.NewText("Not enough Valor.", Color.Orange);
			else if (UseAbility(player))
				commander.Valor -= AbilityCost;
		}

		// A burst of speed for the commander and the party, wherever they are. Returns false if it
		// can't be used now, so nothing is paid.
		protected virtual bool UseAbility(Player player) {
			Rush rush = player.GetModPlayer<Rush>();
			if (rush.Active)
				return false;

			rush.Begin();
			return true;
		}

		protected override void Secondary(Player player) => Orders.ToggleSizing();
	}

	// The full-size banner, carried upright while it is held and not planted
	public class CarriedBanner : PlayerDrawLayer
	{
		public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

		public override bool GetDefaultVisibility(PlayerDrawSet drawInfo) {
			Player player = drawInfo.drawPlayer;
			return !player.dead && player.HeldItem.ModItem is CommandBanner
				&& (player.whoAmI != Main.myPlayer || Orders.Banner == null);
		}

		protected override void Draw(ref PlayerDrawSet drawInfo) {
			Player player = drawInfo.drawPlayer;
			if (drawInfo.shadow != 0f || player.HeldItem.ModItem is not CommandBanner banner)
				return;

			Texture2D texture = ModContent.Request<Texture2D>(banner.StandingTexture).Value;
			var hand = new Vector2(drawInfo.Position.X + player.width / 2 + player.direction * 9, drawInfo.Position.Y + player.height - 6 + player.gfxOffY);
			// The cloth trails behind
			bool flip = player.direction > 0;
			var origin = new Vector2(flip ? texture.Width - CommandBanner.PoleX : CommandBanner.PoleX, texture.Height);
			drawInfo.DrawDataCache.Add(new DrawData(texture, (hand - Main.screenPosition).Floor(), null,
				Lighting.GetColor((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f)), 0f, origin, 1f,
				flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0));
		}
	}
}
