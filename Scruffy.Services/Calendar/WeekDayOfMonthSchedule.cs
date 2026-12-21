using Newtonsoft.Json;

using Scruffy.Data.Enumerations.Calendar;
using Scruffy.Data.Services.Calendar;

namespace Scruffy.Services.Calendar;

/// <summary>
/// Calculates the appointments of a schedule which is based on a day of the week
/// </summary>
public static class WeekDayOfMonthSchedule
{
    #region Constants

    /// <summary>
    /// Number of months for which appointments are calculated
    /// </summary>
    private const int MonthCount = 4;

    #endregion // Constants

    #region Methods

    /// <summary>
    /// Get the time stamps of all appointments
    /// </summary>
    /// <param name="data">Data of the schedule</param>
    /// <param name="startDate">First day of the first month</param>
    /// <param name="appointmentTime">Time of the appointments</param>
    /// <returns>Time stamps</returns>
    public static IEnumerable<DateTime> GetTimeStamps(WeekDayOfMonthData data, DateTime startDate, TimeSpan appointmentTime)
    {
        var endDate = startDate.AddMonths(MonthCount);
        var firstDate = startDate.AddDays((data.DayOfWeek - startDate.DayOfWeek + 7) % 7);

        var dates = data.OccurenceCount == 0
                        ? GetWeeklyDates(firstDate, endDate)
                        : GetMonthlyDates(firstDate, endDate, data.OccurenceCount);

        return dates.Select(obj => obj.Add(appointmentTime))
                    .Where(obj => IsMonthSelected(data, obj.Month));
    }

    /// <summary>
    /// Get a date for every week
    /// </summary>
    /// <param name="firstDate">First date</param>
    /// <param name="endDate">End date</param>
    /// <returns>Dates</returns>
    private static IEnumerable<DateTime> GetWeeklyDates(DateTime firstDate, DateTime endDate)
    {
        for (var date = firstDate; date < endDate; date = date.AddDays(7))
        {
            yield return date;
        }
    }

    /// <summary>
    /// Get the date of the given occurrence of the day in every month. Months without this occurrence are skipped.
    /// </summary>
    /// <param name="firstDate">First occurrence in the first month</param>
    /// <param name="endDate">End date</param>
    /// <param name="occurrence">Number of the occurrence, beginning with one</param>
    /// <returns>Dates</returns>
    private static IEnumerable<DateTime> GetMonthlyDates(DateTime firstDate, DateTime endDate, int occurrence)
    {
        var date = firstDate;

        while (date < endDate)
        {
            var occurrenceDate = date.AddDays(7 * (occurrence - 1));

            if (occurrenceDate.Month == date.Month)
            {
                date = occurrenceDate;

                yield return date;
            }

            var month = date.Month;

            while (date.Month == month)
            {
                date = date.AddDays(7);
            }
        }
    }

    /// <summary>
    /// Check whether appointments are created in a month
    /// </summary>
    /// <param name="data">Data of the schedule</param>
    /// <param name="month">Month</param>
    /// <returns>Are appointments created?</returns>
    private static bool IsMonthSelected(WeekDayOfMonthData data, int month)
    {
        return data.Options switch
               {
                   WeekDayOfMonthSpecialOptions.EvenMonth => month % 2 == 0,
                   WeekDayOfMonthSpecialOptions.UnevenMonth => month % 2 == 1,
                   WeekDayOfMonthSpecialOptions.MonthSelection => data.OptionsData != null
                                                                  && JsonConvert.DeserializeObject<List<int>>(data.OptionsData)?.Contains(month) == true,
                   _ => true
               };
    }

    #endregion // Methods
}