using Terraria;

namespace TerraBot.Core
{
    /// <summary>
    /// Something the bot can be busy with: looting, a boss fight, building. Called once per tick until Finished.
    /// Return the inputs you want. Healing, shelter, dodging and catching falls run before a job and may take over for a while;
    /// attacking is added on top whenever your job leaves the hands free.
    /// </summary>
    /// <summary>A job nobody interferes with: no dodging, no healing, no picking up on the side.</summary>
    public interface IRaw : IJob { }
    public interface IJob
    {
        Inputs Tick(Player p, in MoveStats stats, bool sync);
        bool Finished { get; }
        /// <summary>The Runner this job walks with. Its path is what the overlay draws.</summary>
        Runner Legs { get; }
        string Doing { get; }
        /// <summary>False during a boss fight: walling in only gets you cornered.</summary>
        bool AllowShelter => true;
    }
}
