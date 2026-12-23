namespace Patchbay.E3dc.Messages;

/// <summary>The power modes for <c>EMS_REQ_SET_POWER_MODE</c>.</summary>
public enum EmsMode : byte
{
    /// <summary>The device decides.</summary>
    Normal = 0,

    /// <summary>The battery neither charges nor discharges.</summary>
    Idle = 1,

    /// <summary>Discharge with the given power.</summary>
    Discharge = 2,

    /// <summary>Charge with the given power.</summary>
    Charge = 3,

    /// <summary>Charge from the grid with the given power.</summary>
    GridCharge = 4
}
