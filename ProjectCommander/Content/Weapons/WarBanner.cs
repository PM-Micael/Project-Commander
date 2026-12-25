using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Weapons
{
	public class WarBanner : CommandBanner
	{
		public override void AddRecipes() =>
			CreateRecipe().AddIngredient(ItemID.Silk, 3).AddIngredient(ItemID.Wood, 12).AddTile(TileID.WorkBenches).Register();
	}
}
