namespace Kvartal.DemoCompare.Contracts
{
    // Optional native capabilities shared by the two room adapters.
    public interface IRoomBackend : IDemoBackend
    {
        Reply Probe(Vec3 from, Vec3 to);
        Reply BeginGrab(Vec3 from, Vec3 to);
        Reply MoveGrab(Vec3 target);
        Reply EndGrab();
    }
}
