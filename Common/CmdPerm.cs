using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace TBARX.Common;

public class CmdPerm : ModSystem
{
	static bool localAllowed, localHost;
	public static bool Allowed => Main.netMode != NetmodeID.MultiplayerClient || localAllowed;
	public static bool IsHost => Main.netMode != NetmodeID.MultiplayerClient || localHost;

	public static readonly HashSet<string> Granted = new();
	static readonly byte[] sent = new byte[Main.maxPlayers];

	public static bool ServerIsHost(int who) => who >= 0 && who < Main.maxPlayers && Main.countsAsHostForGameplay[who];
	public static bool ServerAllowed(int who) => ServerIsHost(who) || (Main.player[who].active && Granted.Contains(Main.player[who].name.ToLowerInvariant()));

	public override void ClearWorld()
	{
		Granted.Clear();
		localAllowed = localHost = false;
		RemoteCd = false;
		for (int i = 0; i < sent.Length; i++) sent[i] = 255;
	}

	public override void SaveWorldData(TagCompound tag) { if (Granted.Count > 0) tag["cmdPerm"] = Granted.ToList(); }
	public override void LoadWorldData(TagCompound tag)
	{
		Granted.Clear();
		foreach (string n in tag.GetList<string>("cmdPerm")) Granted.Add(n.ToLowerInvariant());
	}

	public override void PostUpdateEverything()
	{
		if (Main.netMode == NetmodeID.MultiplayerClient && !localAllowed && !RemoteCd) StandLevels.TestCooldowns = false;
		if (Main.netMode != NetmodeID.Server || Main.GameUpdateCount % 30 != 0) return;
		for (int i = 0; i < Main.maxPlayers; i++)
		{
			if (!Main.player[i].active) { sent[i] = 255; continue; }
			byte flags = (byte)((ServerAllowed(i) ? 1 : 0) | (ServerIsHost(i) ? 2 : 0));
			if (flags == sent[i]) continue;
			sent[i] = flags;
			var p = Net.Packet(Msg.CmdPerm); p.Write(flags); p.Send(i);
		}
	}

	public static void ReceiveFlags(byte flags)
	{
		localAllowed = (flags & 1) != 0;
		localHost = (flags & 2) != 0;
	}

	public static (string key, object[] args) Apply(byte op, string name)
	{
		string low = name.Trim().ToLowerInvariant();
		switch (op)
		{
			case 0:
				if (low.Length == 0) return ("Commands.StandPerm.Usage", new object[0]);
				Granted.Add(low);
				return ("Commands.StandPerm.Added", new object[] { name.Trim() });
			case 1:
				if (low.Length == 0) return ("Commands.StandPerm.Usage", new object[0]);
				return Granted.Remove(low) ? ("Commands.StandPerm.Removed", new object[] { name.Trim() }) : ("Commands.StandPerm.NotGranted", new object[] { name.Trim() });
			default:
				return Granted.Count == 0 ? ("Commands.StandPerm.ListEmpty", new object[0]) : ("Commands.StandPerm.List", new object[] { string.Join(", ", Granted.OrderBy(s => s)) });
		}
	}

	public const byte OpLevel = 0, OpCd = 1, OpArrow = 2;
	public static bool RemoteCd;

	public static void SetTestCooldowns(bool on, bool remote)
	{
		StandLevels.TestCooldowns = on;
		RemoteCd = remote && on;
		if (on && !Main.dedServ && Main.LocalPlayer != null)
		{
			var sp = Main.LocalPlayer.GetModPlayer<StandPlayer>();
			sp.TsCooldown = System.Math.Min(sp.TsCooldown, 300); sp.TpCooldown = System.Math.Min(sp.TpCooldown, 300); sp.BlockCooldown = System.Math.Min(sp.BlockCooldown, 300);
		}
	}

	public static void GiveArrowLocal()
	{
		Player p = Main.LocalPlayer;
		int type = ModContent.ItemType<TBARX.Items.StandArrow>();
		Item left = p.GetItem(p.whoAmI, new Item(type), GetItemSettings.InventoryEntityToPlayerInventorySettings);
		if (!left.IsAir) p.QuickSpawnItem(p.GetSource_Misc("TBARX_ArrowCommand"), left.type, left.stack);
	}

	public static void SendAdminSet(int target, byte op, int value)
	{
		var p = Net.Packet(Msg.AdminSet); p.Write((byte)target); p.Write(op); p.Write(value); p.Write((byte)Main.myPlayer); p.Send();
	}

	public static void ServerAdminSet(int from, int target, byte op, int value)
	{
		if (!ServerAllowed(from)) { ChatHelper.SendChatMessageToClient(NetworkText.FromKey("Mods.TBARX.Commands.NoPermission"), Color.Orange, from); return; }
		if (target < 0 || target >= Main.maxPlayers || !Main.player[target].active) return;
		var p = Net.Packet(Msg.AdminSet); p.Write((byte)target); p.Write(op); p.Write(value); p.Write((byte)from); p.Send(target);
	}

	public static void ReceiveAdminSet(int from, byte op, int value)
	{
		var sp = Main.LocalPlayer.GetModPlayer<StandPlayer>();
		string who = from >= 0 && from < Main.maxPlayers ? Main.player[from].name : "?";
		int result;
		if (op == OpLevel)
		{
			sp.RemoteLevel = value; sp.LevelOverride = -1;
			result = value >= 0 ? sp.Level : -1 - sp.Level;
			Main.NewText(value >= 0 ? Loc.T("Commands.StandLevel.ByOther", who, sp.Level) : Loc.T("Commands.StandLevel.AutoByOther", who, sp.Level), new Color(255, 220, 120));
		}
		else if (op == OpArrow)
		{
			GiveArrowLocal();
			result = 1;
			Main.NewText(Loc.T("Commands.StandArrow.ByOther", who), new Color(255, 220, 120));
		}
		else
		{
			SetTestCooldowns(!StandLevels.TestCooldowns, true);
			result = StandLevels.TestCooldowns ? 1 : 0;
			Main.NewText(Loc.T(StandLevels.TestCooldowns ? "Commands.StandCd.OnByOther" : "Commands.StandCd.OffByOther", who), new Color(255, 220, 120));
		}
		var p = Net.Packet(Msg.AdminAck); p.Write((byte)from); p.Write(op); p.Write(result); p.Send();
	}

	public static void ReceiveAck(int target, byte op, int result)
	{
		string name = target >= 0 && target < Main.maxPlayers ? Main.player[target].name : "?";
		string text = op == OpLevel
			? (result >= 0 ? Loc.T("Commands.StandLevel.ForcedOther", name, result) : Loc.T("Commands.StandLevel.AutoOther", name, -1 - result))
			: op == OpArrow ? Loc.T("Commands.StandArrow.GaveOther", name)
			: Loc.T(result == 1 ? "Commands.StandCd.OnOther" : "Commands.StandCd.OffOther", name);
		Main.NewText(text, new Color(255, 220, 120));
	}

	public static void HandleRequest(int from, byte op, string name)
	{
		var (key, args) = ServerIsHost(from) ? Apply(op, name) : ("Commands.StandPerm.HostOnly", new object[0]);
		ChatHelper.SendChatMessageToClient(NetworkText.FromKey("Mods.TBARX." + key, args.Select(a => (object)a.ToString()).ToArray()), new Color(255, 220, 120), from);
	}
}

public class StandPermCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat | CommandType.Console;
	public override string Command => "standperm";
	public override string Usage => Loc.T("Commands.StandPerm.Usage");
	public override string Description => Loc.T("Commands.StandPerm.Description");

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		string a0 = args.Length > 0 ? args[0].ToLowerInvariant() : "";
		byte op = a0 switch { "add" => 0, "remove" => 1, "list" => 2, _ => 255 };
		string name = args.Length > 1 ? string.Join(" ", args, 1, args.Length - 1) : "";
		if (op == 255 || (op < 2 && name.Trim().Length == 0)) { caller.Reply(Usage, Color.Orange); return; }
		if (Main.netMode == NetmodeID.SinglePlayer) { caller.Reply(Loc.T("Commands.StandPerm.SingleOnly"), Color.Orange); return; }
		if (Main.netMode == NetmodeID.Server)
		{
			var (key, rargs) = CmdPerm.Apply(op, name);
			caller.Reply(Loc.T(key, rargs));
			return;
		}
		if (!CmdPerm.IsHost) { caller.Reply(Loc.T("Commands.StandPerm.HostOnly"), Color.Orange); return; }
		var p = Net.Packet(Msg.PermSet); p.Write(op); p.Write(name); p.Send();
	}
}
