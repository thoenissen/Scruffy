using Scruffy.Data.Services.Raid;

namespace Scruffy.Services.Raid;

/// <summary>
/// Calculation of the line-up of a raid appointment
/// </summary>
public static class RaidLineupCalculator
{
    #region Methods

    /// <summary>
    /// Assigns the registrations to the slots of the appointment
    /// </summary>
    /// <param name="slots">Slots, ordered by rank. The assigned registrations are added to them.</param>
    /// <param name="registrations">Registrations, ordered by priority</param>
    /// <returns>Ids of the registrations without a slot, starting with the ones after the deadline</returns>
    public static List<long> AssignSlots(IReadOnlyList<RaidAppointmentSlotData> slots, IReadOnlyList<(long Id, int Rank, bool IsBeforeDeadline)> registrations)
    {
        var remainingRegistrations = new List<long>();

        foreach (var (id, rank, _) in registrations.Where(obj => obj.IsBeforeDeadline))
        {
            var slot = slots.FirstOrDefault(obj => obj.SlotCount > obj.Registrations.Count
                                                   && obj.Rank >= rank);

            if (slot != null)
            {
                slot.Registrations.Add(id);
            }
            else
            {
                remainingRegistrations.Add(id);
            }
        }

        var substitutesBench = registrations.Where(obj => obj.IsBeforeDeadline == false)
                                            .Select(obj => obj.Id)
                                            .ToList();

        foreach (var registrationId in remainingRegistrations)
        {
            var slot = slots.FirstOrDefault(obj => obj.SlotCount > obj.Registrations.Count);

            if (slot != null)
            {
                slot.Registrations.Add(registrationId);
            }
            else
            {
                substitutesBench.Add(registrationId);
            }
        }

        return substitutesBench;
    }

    #endregion // Methods
}