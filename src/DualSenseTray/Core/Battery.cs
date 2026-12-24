namespace DualSenseTray.Core;

public enum PowerState
{
    Unknown,
    Discharging,
    Charging,
    Full,
    NotCharging,
}

/// <summary>Battery state from one input report. Percent is null when the controller reports a fault.</summary>
public readonly record struct BatteryReading(int? Percent, PowerState State)
{
    /// <summary>
    /// Decodes the controller's battery byte. The low four bits are the level in steps of 10%
    /// (0 = 0-9%, 1 = 10-19%, ... 10 = 100%), so we show the middle of the step.
    /// The high four bits are the charging state.
    /// </summary>
    public static BatteryReading FromStatusByte(byte status)
    {
        int level = status & 0x0F;
        int percent = level >= 10 ? 100 : level * 10 + 5;

        return (status >> 4) switch
        {
            0x0 => new BatteryReading(percent, PowerState.Discharging),
            0x1 => new BatteryReading(percent, PowerState.Charging),
            0x2 => new BatteryReading(100, PowerState.Full),
            // Voltage or temperature out of range: the controller has paused charging.
            0xA or 0xB => new BatteryReading(null, PowerState.NotCharging),
            _ => new BatteryReading(null, PowerState.Unknown),
        };
    }
}
