using ProjectCommander.Common;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Items
{
	// Opens the wheel of party members, to give them orders paid for with Valor
	public class CommandWhistle : ModItem
	{
		public override void SetDefaults() {
			Item.width = Item.height = 28;
			Item.useTime = Item.useAnimation = 20;
			Item.useStyle = ItemUseStyleID.HoldUp;
			Item.noMelee = true;
			Item.rare = ItemRarityID.Blue;
		}

		public override bool? UseItem(Player player) {
			if (player.whoAmI == Main.myPlayer)
				PartyWheel.Toggle();
			return true;
		}

		public override void AddRecipes() =>
			CreateRecipe().AddIngredient(ItemID.Wood, 8).AddTile(TileID.WorkBenches).Register();
	}
}
