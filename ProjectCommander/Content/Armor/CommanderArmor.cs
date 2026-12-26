using ProjectCommander.Common;
using ProjectCommander.Content.Accessories;
using ProjectCommander.Content.Buffs;
using ProjectCommander.Content.Items;
using ProjectCommander.Content.Weapons;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Armor
{
	// The first Commander set, sold by the Merchant. It borrows the pirate vanity look until it has
	// art of its own.
	public abstract class CommanderPiece : ModItem
	{
		protected abstract int Look { get; }
		protected abstract int Defense { get; }
		protected virtual int Price => Item.buyPrice(silver: 5);
		protected virtual int Valor => 0; // added to the most the commander can hold

		public override string Texture => "Terraria/Images/Item_" + Look;

		public override void UpdateEquip(Player player) => player.GetModPlayer<CommanderPlayer>().MaxValor += Valor;

		public override void SetDefaults() {
			Item.CloneDefaults(Look);
			Item.vanity = false;
			Item.defense = Defense;
			Item.value = Price;
		}
	}

	public class CommanderHat : CommanderPiece
	{
		protected override int Look => ItemID.PirateHat;
		protected override int Defense => 2;
		protected override int Valor => 5;

		public override bool IsArmorSet(Item head, Item body, Item legs) =>
			body.type == ModContent.ItemType<CommanderCoat>() && legs.type == ModContent.ItemType<CommanderTrousers>();

		public override void UpdateArmorSet(Player player) {
			player.setBonus = "Grants the Commander buff\n+1 party slot";
			player.GetModPlayer<CommanderPlayer>().PartySlots++;
			player.AddBuff(ModContent.BuffType<InCommand>(), 2);
		}
	}

	public class CommanderCoat : CommanderPiece
	{
		protected override int Look => ItemID.PirateShirt;
		protected override int Defense => 3;
		protected override int Valor => 5;
	}

	public class CommanderTrousers : CommanderPiece
	{
		protected override int Look => ItemID.PiratePants;
		protected override int Defense => 2;
		protected override int Valor => 5;
	}

	public class CommanderShop : GlobalNPC
	{
		public override void ModifyShop(NPCShop shop) {
			if (shop.NpcType != NPCID.Merchant)
				return;

			shop.Add(ModContent.ItemType<CommanderHat>());
			shop.Add(ModContent.ItemType<CommanderCoat>());
			shop.Add(ModContent.ItemType<CommanderTrousers>());
		}
	}

	// Type /commander in chat for the set, for characters made before it existed
	public class CommanderSetCommand : ModCommand
	{
		public override string Command => "commander";
		public override CommandType Type => CommandType.Chat;
		public override string Description => "Gives all the Commander gear (testing)";

		public override void Action(CommandCaller caller, string input, string[] args) {
			foreach (int type in new[] { ModContent.ItemType<CommanderHat>(), ModContent.ItemType<CommanderCoat>(), ModContent.ItemType<CommanderTrousers>(),
				ModContent.ItemType<WarBanner>(), ModContent.ItemType<WarHorn>(),
				ModContent.ItemType<CommanderBadge>(),
				ModContent.ItemType<CommandantHat>(), ModContent.ItemType<CommandantCoat>(),
				ModContent.ItemType<CommandantTrousers>(), ModContent.ItemType<CommandantStandard>(), ModContent.ItemType<CommandWhistle>() })
				caller.Player.QuickSpawnItem(caller.Player.GetSource_Misc("CommanderCommand"), type);
		}
	}
}
