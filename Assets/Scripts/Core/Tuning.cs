namespace MossBot
{
    /// <summary>Numbers from 상세 기획서 §6 (Unity 초기 프로토타입 기준 수치) plus a few prototype extras.</summary>
    public static class Tuning
    {
        public const float WalkSpeed = 5.5f;
        public const float DashMultiplier = 1.6f;
        public const float JumpHeight = 1.5f;
        public const float Gravity = 22f;
        public const float CartSpeed = 11f;
        public const float MagnetRange = 6f;
        public const float BaseBattery = 100f;
        public const float ToolDrain = 2.5f;     // per second while the multitool fires
        public const float DashDrain = 3f;       // per second while dashing
        public const float PadCharge = 25f;      // per second
        public const float BeaconCharge = 12f;   // per second
        public const float SprinklerRadius = 8f;
        public const float SprinklerSpread = 2.5f; // seconds for the green circle to grow
        public const float RobotSlopeLimit = 28f;  // the 30° gravel slope is too steep on foot
        public const int BaseSlots = 4;
        public const int StackSize = 5;
        public const int BaseWaterTank = 10;
        public const float DewInterval = 45f;
        public const int DewMax = 5;
        public const float UnitTime = 1.0f;       // seconds per resource unit with the basic magnet
        public const float WaterSuckRate = 2f;    // water per second from a puddle
        public const float SprayWaterPerSec = 1.6f;
        public const float UnloadRadius = 7f;     // auto-unload into base storage
        public const float ChargeRadius = 2.4f;
        public const float LowBattery = 0.3f;
        public const float CriticalBattery = 0.15f;
    }
}
