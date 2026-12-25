using ProjectCommander.Common;
using ProjectCommander.Content.Buffs;
using ProjectCommander.Content.Weapons;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace ProjectCommander.Content.Armor
{
	// The second set, sold by the Clothier. It borrows the steampunk vanity look for now.
	public class CommandantHat : CommanderPiece
	{
		protected override int Look => ItemID.SteampunkHat;
		protected override int Defense => 6;
		protected override int Price => Item.buyPrice(gold: 2);

		public override bool IsArmorSet(Item head, Item body, Item legs) =>
			body.type == ModContent.ItemType<CommandantCoat>() && legs.type == ModContent.ItemType<CommandantTrousers>();

		public override void UpdateArmorSet(Player player) {
			player.setBonus = "Grants the Commander buff\n+2 party slots\nYour party deals 50% more damage and has 10 more defense";
			CommanderPlayer commander = player.GetModPlayer<CommanderPlayer>();
			commander.PartySlots += 2;
			commander.AllyDamage += 0.5f;
			commander.AllyDefense += 10;
			player.AddBuff(ModContent.BuffType<InCommand>(), 2);
		}
	}

	public class CommandantCoat : CommanderPiece
	{
		protected override int Look => ItemID.SteampunkShirt;
		protected override int Defense => 7;
		protected override int Price => Item.buyPrice(gold: 2);
	}

	public class CommandantTrousers : CommanderPiece
	{
		protected override int Look => ItemID.SteampunkPants;
		protected override int Defense => 6;
		protected override int Price => Item.buyPrice(gold: 2);
	}

	public class CommandantShop : GlobalNPC
	{
		public override void ModifyShop(NPCShop shop) {
			// He only arrives once Skeletron is beaten
			if (shop.NpcType != NPCID.Clothier)
				return;

			shop.Add(ModContent.ItemType<CommandantHat>());
			shop.Add(ModContent.ItemType<CommandantCoat>());
			shop.Add(ModContent.ItemType<CommandantTrousers>());
			shop.Add(ModContent.ItemType<CommandantStandard>());
		}
	}
}
