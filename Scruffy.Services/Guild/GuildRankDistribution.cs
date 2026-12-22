using Scruffy.Data.Services.Guild;

namespace Scruffy.Services.Guild;

/// <summary>
/// Distributes the ranks of a guild to its members
/// </summary>
public class GuildRankDistribution
{
    #region Fields

    /// <summary>
    /// Ranks, beginning with the highest order
    /// </summary>
    private readonly List<GuildRankDistributionData> _ranks;

    /// <summary>
    /// Ranks with free slots, beginning with the lowest order
    /// </summary>
    private readonly Stack<GuildRankAssignmentData> _freeRanks;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="ranks">Ranks, beginning with the highest order. There has to be at least one rank.</param>
    /// <param name="userCount">Number of users</param>
    public GuildRankDistribution(List<GuildRankDistributionData> ranks, int userCount)
    {
        _ranks = ranks;
        _freeRanks = new Stack<GuildRankAssignmentData>(ranks.Select(obj => new GuildRankAssignmentData
                                                                            {
                                                                                RankId = obj.Id,
                                                                                Order = obj.Order,
                                                                                Slots = (int)Math.Round(obj.Percentage * userCount, MidpointRounding.AwayFromZero)
                                                                            }));

        // A guild without ranks is an error, even if there is no user
        _freeRanks.Peek();
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Take a slot for the next user. The users have to be processed in descending order of their points.
    /// </summary>
    /// <returns>Rank which the user has earned</returns>
    public GuildRankAssignmentData TakeSlot()
    {
        if (_freeRanks.Peek().Slots <= 0)
        {
            _freeRanks.Pop();
        }

        var rank = _freeRanks.Peek();

        --rank.Slots;

        return rank;
    }

    /// <summary>
    /// Get the rank which is assigned next to reach the earned rank. A user moves only one rank at a time.
    /// </summary>
    /// <param name="currentRankId">Id of the current rank</param>
    /// <param name="earnedRank">Earned rank</param>
    /// <returns>Id of the rank</returns>
    public int GetNextRankId(int? currentRankId, GuildRankAssignmentData earnedRank)
    {
        var currentRank = _ranks.FirstOrDefault(obj => obj.Id == currentRankId);

        if (currentRank == null)
        {
            return _ranks.OrderByDescending(obj => obj.Order)
                         .Select(obj => obj.Id)
                         .FirstOrDefault();
        }

        if (Math.Abs(currentRank.Order - earnedRank.Order) > 1)
        {
            var nextOrder = earnedRank.Order > currentRank.Order
                                ? currentRank.Order + 1
                                : currentRank.Order - 1;

            return _ranks.Where(obj => obj.Order == nextOrder)
                         .Select(obj => obj.Id)
                         .FirstOrDefault();
        }

        return earnedRank.RankId;
    }

    #endregion // Methods
}