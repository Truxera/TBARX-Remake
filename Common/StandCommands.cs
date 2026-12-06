using System;
using Terraria;
using Terraria.ModLoader;
using TBARX.Content;

namespace TBARX.Common;

public class StandCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat;
	public override string Command => "stand";
	public override string Usage => Loc.T("Commands.Stand.Usage");
	public override string Description => Loc.T("Commands.Stand.Description");

	static bool Parse(string a, out StandId id)
	{
		id = a switch { "sp" => StandId.StarPlatinum, "tw" => StandId.TheWorld, "kc" => StandId.KingCrimson, "hg" => StandId.HierophantGreen, "sc" => StandId.SilverChariot, "mr" => StandId.MagiciansRed, "none" => StandId.None, _ => (StandId)(-1) };
		return (int)id >= 0;
	}

	public static Player FindPlayer(string name)
	{
		foreach (Player p in Main.player) if (p.active && string.Equals(p.name, name, StringComparison.OrdinalIgnoreCase)) return p;
		foreach (Player p in Main.player) if (p.active && p.name.StartsWith(name, StringComparison.OrdinalIgnoreCase)) return p;
		return null;
	}

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		if (!CmdPerm.Allowed) { caller.Reply(Loc.T("Commands.NoPermission"), Microsoft.Xna.Framework.Color.Orange); return; }
		if (args.Length == 0 || !Parse(args[0].ToLowerInvariant(), out StandId id)) { caller.Reply(Usage, Microsoft.Xna.Framework.Color.Orange); return; }
		Player me = caller.Player;
		if (args.Length == 1)
		{
			me.GetModPlayer<StandPlayer>().ReceiveStand(id, null);
			caller.Reply(Loc.T(id != StandId.None ? "Commands.Stand.ReplyKeys" : "Commands.Stand.Reply", StandPlayer.StandName(id)));
			return;
		}
		string name = string.Join(" ", args, 1, args.Length - 1);
		Player target = FindPlayer(name);
		if (target == null) { caller.Reply(Loc.T("Commands.Stand.NotFound", name), Microsoft.Xna.Framework.Color.Orange); return; }
		if (target.whoAmI == me.whoAmI || Main.netMode == Terraria.ID.NetmodeID.SinglePlayer) me.GetModPlayer<StandPlayer>().ReceiveStand(id, null);
		else
		{
			var pk = Net.Packet(Msg.GiveStand); pk.Write((byte)target.whoAmI); pk.Write((byte)id); pk.Write(me.name); pk.Send();
		}
		caller.Reply(Loc.T("Commands.Stand.Gave", StandPlayer.StandName(id), target.name));
	}
}

public class StandDevCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat;
	public override string Command => "standdev";
	public override string Usage => "/standdev [reset]";
	public override string Description => Loc.T("Commands.StandDev.Description");

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		if (!CmdPerm.Allowed) { caller.Reply(Loc.T("Commands.NoPermission"), Microsoft.Xna.Framework.Color.Orange); return; }
		var sp = caller.Player.GetModPlayer<StandPlayer>();
		if (args.Length > 0 && args[0].ToLowerInvariant() == "reset") { sp.DevOverride.Clear(); caller.Reply(Loc.T("Commands.StandDev.Reset")); return; }
		sp.DevMode = !sp.DevMode;
		caller.Reply(Loc.T(sp.DevMode ? "Commands.StandDev.On" : "Commands.StandDev.Off"));
	}
}

public class StandLevelCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat;
	public override string Command => "standlevel";
	public override string Usage => Loc.T("Commands.StandLevel.Usage");
	public override string Description => Loc.T("Commands.StandLevel.Description");

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		if (!CmdPerm.Allowed) { caller.Reply(Loc.T("Commands.NoPermission"), Microsoft.Xna.Framework.Color.Orange); return; }
		if (args.Length == 0) { caller.Reply(Usage, Microsoft.Xna.Framework.Color.Orange); return; }
		int lv = int.TryParse(args[0], out int n) ? StandLevels.Clamp(n) : -1;
		Player target = caller.Player;
		if (args.Length > 1)
		{
			string name = string.Join(" ", args, 1, args.Length - 1);
			target = StandCommand.FindPlayer(name);
			if (target == null) { caller.Reply(Loc.T("Commands.Stand.NotFound", name), Microsoft.Xna.Framework.Color.Orange); return; }
		}
		if (target.whoAmI == caller.Player.whoAmI || Main.netMode == Terraria.ID.NetmodeID.SinglePlayer)
		{
			var sp = caller.Player.GetModPlayer<StandPlayer>();
			sp.LevelOverride = lv; sp.RemoteLevel = -1;
			caller.Reply(lv >= 0 ? Loc.T("Commands.StandLevel.Forced", lv) : Loc.T("Commands.StandLevel.Auto", sp.Level));
			return;
		}
		CmdPerm.SendAdminSet(target.whoAmI, CmdPerm.OpLevel, lv);
	}
}

public class StandCooldownTestCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat;
	public override string Command => "standcd";
	public override string Usage => Loc.T("Commands.StandCd.Usage");
	public override string Description => Loc.T("Commands.StandCd.Description");

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		if (!CmdPerm.Allowed) { caller.Reply(Loc.T("Commands.NoPermission"), Microsoft.Xna.Framework.Color.Orange); return; }
		Player target = caller.Player;
		if (args.Length > 0)
		{
			string name = string.Join(" ", args);
			target = StandCommand.FindPlayer(name);
			if (target == null) { caller.Reply(Loc.T("Commands.Stand.NotFound", name), Microsoft.Xna.Framework.Color.Orange); return; }
		}
		if (target.whoAmI == caller.Player.whoAmI || Main.netMode == Terraria.ID.NetmodeID.SinglePlayer)
		{
			CmdPerm.SetTestCooldowns(!StandLevels.TestCooldowns, false);
			caller.Reply(Loc.T(StandLevels.TestCooldowns ? "Commands.StandCd.On" : "Commands.StandCd.Off"));
			return;
		}
		CmdPerm.SendAdminSet(target.whoAmI, CmdPerm.OpCd, 0);
	}
}

public class StandArrowCommand : ModCommand
{
	public override CommandType Type => CommandType.Chat;
	public override string Command => "standarrow";
	public override string Usage => Loc.T("Commands.StandArrow.Usage");
	public override string Description => Loc.T("Commands.StandArrow.Description");

	public override void Action(CommandCaller caller, string input, string[] args)
	{
		if (!CmdPerm.Allowed) { caller.Reply(Loc.T("Commands.NoPermission"), Microsoft.Xna.Framework.Color.Orange); return; }
		Player target = caller.Player;
		if (args.Length > 0)
		{
			string name = string.Join(" ", args);
			target = StandCommand.FindPlayer(name);
			if (target == null) { caller.Reply(Loc.T("Commands.Stand.NotFound", name), Microsoft.Xna.Framework.Color.Orange); return; }
		}
		if (target.whoAmI == caller.Player.whoAmI || Main.netMode == Terraria.ID.NetmodeID.SinglePlayer)
		{
			CmdPerm.GiveArrowLocal();
			caller.Reply(Loc.T("Commands.StandArrow.Gave"));
			return;
		}
		CmdPerm.SendAdminSet(target.whoAmI, CmdPerm.OpArrow, 1);
	}
}
