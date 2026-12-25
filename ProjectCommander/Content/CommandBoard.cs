using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content
{
	public class CommandBoard : ModItem
	{
		public override void SetDefaults() {
			Item.DefaultToPlaceableTile(ModContent.TileType<CommandBoardTile>());
			Item.width = 32;
			Item.height = 32;
		}

		public override void AddRecipes() =>
			CreateRecipe().AddIngredient(ItemID.Wood, 10).Register(); // by hand, from the start
	}
}
