using System.Collections.Generic;

using Microsoft.VisualStudio.TestTools.UnitTesting;

using Scruffy.Data.Services.Raid;
using Scruffy.Services.Raid;

namespace Scruffy.Services.Test;

/// <summary>
/// Tests for <see cref="RaidLineupCalculator"/>
/// </summary>
[TestClass]
public class RaidLineupCalculatorTests
{
    #region Methods

    /// <summary>
    /// A registration gets the first free slot whose rank is at least the rank of the user
    /// </summary>
    [TestMethod]
    public void RegistrationGetsFirstSlotMatchingItsRank()
    {
        var slots = new List<RaidAppointmentSlotData>
                    {
                        CreateSlot(1, 1),
                        CreateSlot(2, 1),
                        CreateSlot(3, 1)
                    };

        var substitutesBench = RaidLineupCalculator.AssignSlots(slots, [(10, 2, true), (11, 2, true)]);

        Assert.IsEmpty(slots[0].Registrations);
        CollectionAssert.AreEqual(new List<long>
                                  {
                                      10
                                  },
                                  slots[1].Registrations);
        CollectionAssert.AreEqual(new List<long>
                                  {
                                      11
                                  },
                                  slots[2].Registrations);
        Assert.IsEmpty(substitutesBench);
    }

    /// <summary>
    /// Registrations without a matching slot fill the free slots after all matching registrations are assigned
    /// </summary>
    [TestMethod]
    public void RemainingRegistrationsFillFreeSlotsLast()
    {
        var slots = new List<RaidAppointmentSlotData>
                    {
                        CreateSlot(1, 2)
                    };

        var substitutesBench = RaidLineupCalculator.AssignSlots(slots, [(10, 5, true), (11, 5, true), (12, 1, true)]);

        CollectionAssert.AreEqual(new List<long>
                                  {
                                      12,
                                      10
                                  },
                                  slots[0].Registrations);
        CollectionAssert.AreEqual(new List<long>
                                  {
                                      11
                                  },
                                  substitutesBench);
    }

    /// <summary>
    /// Registrations after the deadline get no slot, even if there are free ones
    /// </summary>
    [TestMethod]
    public void RegistrationsAfterDeadlineAreSubstitutes()
    {
        var slots = new List<RaidAppointmentSlotData>
                    {
                        CreateSlot(1, 2)
                    };

        var substitutesBench = RaidLineupCalculator.AssignSlots(slots, [(10, 1, false), (11, 1, true)]);

        CollectionAssert.AreEqual(new List<long>
                                  {
                                      11
                                  },
                                  slots[0].Registrations);
        CollectionAssert.AreEqual(new List<long>
                                  {
                                      10
                                  },
                                  substitutesBench);
    }

    /// <summary>
    /// Registrations after the deadline are listed before the ones for which no slot was left
    /// </summary>
    [TestMethod]
    public void RegistrationsAfterDeadlineAreFirstOnSubstitutesBench()
    {
        var slots = new List<RaidAppointmentSlotData>
                    {
                        CreateSlot(1, 1)
                    };

        var substitutesBench = RaidLineupCalculator.AssignSlots(slots, [(10, 1, true), (11, 1, true), (12, 1, false)]);

        CollectionAssert.AreEqual(new List<long>
                                  {
                                      10
                                  },
                                  slots[0].Registrations);
        CollectionAssert.AreEqual(new List<long>
                                  {
                                      12,
                                      11
                                  },
                                  substitutesBench);
    }

    /// <summary>
    /// Creates an empty slot
    /// </summary>
    /// <param name="rank">Rank</param>
    /// <param name="slotCount">Slot count</param>
    /// <returns>Slot</returns>
    private static RaidAppointmentSlotData CreateSlot(int rank, long slotCount)
    {
        return new RaidAppointmentSlotData
               {
                   ExperienceLevelId = rank,
                   Rank = rank,
                   SlotCount = slotCount,
                   Registrations = []
               };
    }

    #endregion // Methods
}