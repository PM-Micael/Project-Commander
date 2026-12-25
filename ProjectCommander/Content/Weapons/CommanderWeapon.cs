using ProjectCommander.Common;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Weapons
{
	// Weapons that do no harm themselves. Left click marks a target unless the weapon says otherwise;
	// right click is each one's own.
	public abstract class CommanderWeapon : ModItem
	{
		public override void SetDefaults() {
			Item.width = 32;
			Item.height = 32;
			Item.useTime = Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.noMelee = true;
			Item.rare = ItemRarityID.Blue;
		}

		public override bool AltFunctionUse(Player player) => true;

		public override bool? UseItem(Player player) {
			if (player.whoAmI != Main.myPlayer)
				return true;

			if (player.altFunctionUse == 2)
				Secondary(player);
			else
				Primary(player);
			return true;
		}

		protected virtual void Primary(Player player) => Orders.Mark(Main.MouseWorld);

		protected abstract void Secondary(Player player);
	}
}
