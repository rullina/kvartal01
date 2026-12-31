namespace Kvartal.Vehicles.Pilot
{
    public static class VehicleContactSource
    {
        // Capture the original vehicle during game startup. ActiveCar is null on foot.
        public static NivaPilotCar ConfiguredCar(NivaPilot pilot) => pilot.Car;
    }
}
