using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

using Scruffy.Data.Entity;
using Scruffy.Data.Entity.Repositories.Calendar;
using Scruffy.Data.Entity.Repositories.Discord;
using Scruffy.Data.Entity.Repositories.Raid;
using Scruffy.Data.Entity.Tables.Raid;
using Scruffy.Data.Enumerations.Raid;
using Scruffy.Services.Raid;
using Scruffy.Services.WebApi;
using Scruffy.WebApp.DTOs.Raid;

namespace Scruffy.WebApp.Components.Pages.Raid;

/// <summary>
/// Raid commit page
/// </summary>
[Authorize(Roles = "PrivilegedMember")]
public partial class RaidCommitPage
{
    #region Fields

    /// <summary>
    /// Available appointments for selection
    /// </summary>
    private List<RaidAppointmentDTO> _appointments;

    /// <summary>
    /// Appointment ID
    /// </summary>
    private long? _appointmentId;

    /// <summary>
    /// Configuration ID
    /// </summary>
    private long? _configurationId;

    /// <summary>
    /// Timestamp of the appointment
    /// </summary>
    private DateTime? _appointmentTimeStamp;

    /// <summary>
    /// Commit users
    /// </summary>
    private List<RaidCommitUserDTO> _users;

    /// <summary>
    /// Is the selected appointment already committed (readonly)?
    /// </summary>
    private bool _isReadOnly;

    /// <summary>
    /// Is the commit completed?
    /// </summary>
    private bool _isCommitted;

    /// <summary>
    /// Error message
    /// </summary>
    private string _errorMessage;

    /// <summary>
    /// Is the commit in progress?
    /// </summary>
    private bool _isCommitting;

    /// <summary>
    /// Is the add-player overlay visible?
    /// </summary>
    private bool _isAddPlayerOverlayVisible;

    /// <summary>
    /// Search filter for the add-player overlay
    /// </summary>
    private string _addPlayerSearchFilter = string.Empty;

    /// <summary>
    /// All available guild members for the picker
    /// </summary>
    private List<RaidCommitUserDTO> _allGuildMembers;

    /// <summary>
    /// Reference to the search input element
    /// </summary>
    private ElementReference _searchInput;

    /// <summary>
    /// Should the search input be focused on next render?
    /// </summary>
    private bool _focusSearchInput;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Message builder
    /// </summary>
    [Inject]
    private RaidMessageBuilder MessageBuilder { get; set; }

    /// <summary>
    /// Discord bot connector
    /// </summary>
    [Inject]
    private DiscordBotConnector DiscordBotConnector { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Handle status change for a user
    /// </summary>
    /// <param name="user">User</param>
    /// <param name="changeEventArgs">Change event args</param>
    private static void OnStatusChanged(RaidCommitUserDTO user, ChangeEventArgs changeEventArgs)
    {
        user.Status = (string)changeEventArgs.Value switch
                      {
                          "substitute" => RaidParticipationStatus.Substitute,
                          "noshow" => RaidParticipationStatus.NoShow,
                          "lateregistration" => RaidParticipationStatus.LateRegistration,
                          _ => RaidParticipationStatus.Played
                      };
    }

    /// <summary>
    /// Convert the role wish value to a string for the select element
    /// </summary>
    /// <param name="isRoleWishFulfilled">Role wish fulfilled value</param>
    /// <returns>String representation</returns>
    private static string RoleWishToString(bool? isRoleWishFulfilled)
    {
        return isRoleWishFulfilled switch
               {
                   true => "fulfilled",
                   false => "notfulfilled",
                   null => "none"
               };
    }

    /// <summary>
    /// Handle role wish change for a user
    /// </summary>
    /// <param name="user">User</param>
    /// <param name="changeEventArgs">Change event args</param>
    private static void OnRoleWishChanged(RaidCommitUserDTO user, ChangeEventArgs changeEventArgs)
    {
        user.IsRoleWishFulfilled = (string)changeEventArgs.Value switch
                                   {
                                       "fulfilled" => true,
                                       "notfulfilled" => false,
                                       _ => null
                                   };
    }

    /// <summary>
    /// Get the users of a committed appointment
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="appointmentId">Id of the appointment</param>
    /// <param name="experienceLevels">Experience levels</param>
    /// <param name="fallbackExperienceLevel">Experience level of users without an experience level</param>
    /// <returns>Users</returns>
    private static List<RaidCommitUserDTO> GetCommittedUsers(RepositoryFactory dbFactory, long appointmentId, List<RaidExperienceLevelDTO> experienceLevels, RaidExperienceLevelDTO fallbackExperienceLevel)
    {
        return dbFactory.GetRepository<RaidRegistrationRepository>()
                        .GetQuery()
                        .Where(obj => obj.AppointmentId == appointmentId
                                      && obj.State != RegistrationState.Removed)
                        .Select(obj => new
                                       {
                                           obj.UserId,
                                           DiscordAccountId = obj.User
                                                                 .DiscordAccounts
                                                                 .Select(obj2 => obj2.Id)
                                                                 .FirstOrDefault(),
                                           Name = obj.User.DiscordAccounts
                                                          .Select(account => account.Members
                                                                                    .Where(member => member.ServerId == WebAppConfiguration.DiscordServerId)
                                                                                    .Select(member => member.Name)
                                                                                    .FirstOrDefault())
                                                          .FirstOrDefault()
                                                      ?? obj.User.UserName,
                                           obj.User.RaidExperienceLevelId,
                                           obj.State,
                                           obj.Points,
                                           obj.IsRoleWishFulfilled
                                       })
                        .AsEnumerable()
                        .Select(entry =>
                                {
                                    var experienceLevel = experienceLevels.FirstOrDefault(obj => obj.Id == entry.RaidExperienceLevelId)
                                                              ?? fallbackExperienceLevel;

                                    var status = entry.State switch
                                                 {
                                                     RegistrationState.Played => RaidParticipationStatus.Played,
                                                     RegistrationState.Substitute => RaidParticipationStatus.Substitute,
                                                     RegistrationState.NoShow => RaidParticipationStatus.NoShow,
                                                     RegistrationState.LateRegistration => RaidParticipationStatus.LateRegistration,
                                                     RegistrationState.Removed => RaidParticipationStatus.Removed,
                                                     _ => RaidParticipationStatus.Played
                                                 };

                                    return new RaidCommitUserDTO
                                           {
                                               UserId = entry.UserId,
                                               DiscordAccountId = entry.DiscordAccountId,
                                               Name = entry.Name,
                                               ParticipationPoints = experienceLevel.ParticipationPoints,
                                               Status = status,
                                               Points = entry.Points,
                                               ExperienceLevelDescription = experienceLevel.Description,
                                               IsRoleWishFulfilled = entry.IsRoleWishFulfilled
                                           };
                                })
                        .OrderByDescending(obj => obj.Points)
                        .ToList();
    }

    /// <summary>
    /// Get the users of an appointment which is not yet committed
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="appointment">Appointment</param>
    /// <param name="experienceLevels">Experience levels</param>
    /// <param name="fallbackExperienceLevel">Experience level of users without an experience level</param>
    /// <returns>Users</returns>
    private static List<RaidCommitUserDTO> GetRegisteredUsers(RepositoryFactory dbFactory, RaidAppointmentDTO appointment, List<RaidExperienceLevelDTO> experienceLevels, RaidExperienceLevelDTO fallbackExperienceLevel)
    {
        return dbFactory.GetRepository<RaidRegistrationRepository>()
                        .GetQuery()
                        .Where(obj => obj.AppointmentId == appointment.Id)
                        .Select(obj => new
                                       {
                                           obj.UserId,
                                           DiscordAccountId = obj.User
                                                                 .DiscordAccounts
                                                                 .Select(obj2 => obj2.Id)
                                                                 .FirstOrDefault(),
                                           Name = obj.User.DiscordAccounts
                                                          .Select(account => account.Members
                                                                                    .Where(member => member.ServerId == WebAppConfiguration.DiscordServerId)
                                                                                    .Select(member => member.Name)
                                                                                    .FirstOrDefault())
                                                          .FirstOrDefault()
                                                      ?? obj.User.UserName,
                                           obj.User.RaidExperienceLevelId,
                                           obj.LineupExperienceLevelId,
                                           obj.RegistrationTimeStamp,
                                           HasRoleWish = obj.RaidRegistrationRoleAssignments.Any()
                                       })
                        .AsEnumerable()
                        .Select(entry =>
                                {
                                    var experienceLevel = experienceLevels.FirstOrDefault(obj => obj.Id == entry.RaidExperienceLevelId)
                                                              ?? fallbackExperienceLevel;

                                    var status = entry.RegistrationTimeStamp > appointment.Deadline
                                                     ? RaidParticipationStatus.LateRegistration
                                                     : entry.LineupExperienceLevelId is null
                                                         ? RaidParticipationStatus.Substitute
                                                         : RaidParticipationStatus.Played;

                                    return new RaidCommitUserDTO
                                           {
                                               UserId = entry.UserId,
                                               DiscordAccountId = entry.DiscordAccountId,
                                               Name = entry.Name,
                                               ParticipationPoints = experienceLevel.ParticipationPoints,
                                               Status = status,
                                               ExperienceLevelDescription = experienceLevel.Description,
                                               IsRoleWishFulfilled = entry.HasRoleWish
                                                                         ? false
                                                                         : null
                                           };
                                })
                        .OrderByDescending(obj => obj.Points)
                        .ToList();
    }

    /// <summary>
    /// Get all guild members
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <param name="experienceLevels">Experience levels</param>
    /// <param name="fallbackExperienceLevel">Experience level of users without an experience level</param>
    /// <returns>Guild members</returns>
    private static List<RaidCommitUserDTO> GetGuildMembers(RepositoryFactory dbFactory, List<RaidExperienceLevelDTO> experienceLevels, RaidExperienceLevelDTO fallbackExperienceLevel)
    {
        return dbFactory.GetRepository<DiscordServerMemberRepository>()
                        .GetQuery()
                        .Where(obj => obj.ServerId == WebAppConfiguration.DiscordServerId)
                        .Select(obj => new
                                       {
                                           obj.AccountId,
                                           obj.Name,
                                           obj.Account.UserId,
                                           obj.Account.User.RaidExperienceLevelId
                                       })
                        .AsEnumerable()
                        .Select(obj =>
                                {
                                    var experienceLevel = experienceLevels.FirstOrDefault(level => level.Id == obj.RaidExperienceLevelId)
                                                              ?? fallbackExperienceLevel;

                                    return new RaidCommitUserDTO
                                           {
                                               UserId = obj.UserId,
                                               DiscordAccountId = obj.AccountId,
                                               Name = obj.Name,
                                               ParticipationPoints = experienceLevel.ParticipationPoints,
                                               Status = RaidParticipationStatus.Substitute,
                                               ExperienceLevelDescription = experienceLevel.Description
                                           };
                                })
                        .OrderBy(obj => obj.Name)
                        .ToList();
    }

    /// <summary>
    /// Remove a user from the commit list
    /// </summary>
    /// <param name="user">User to remove</param>
    private void OnRemoveUser(RaidCommitUserDTO user)
    {
        _users?.Remove(user);
    }

    /// <summary>
    /// Open the add-player overlay
    /// </summary>
    private void OnOpenAddPlayerOverlay()
    {
        _addPlayerSearchFilter = string.Empty;
        _isAddPlayerOverlayVisible = true;
        _focusSearchInput = true;
    }

    /// <summary>
    /// Close the add-player overlay
    /// </summary>
    private void OnCloseAddPlayerOverlay()
    {
        _isAddPlayerOverlayVisible = false;
    }

    /// <summary>
    /// Add a guild member to the commit list
    /// </summary>
    /// <param name="member">Guild member to add</param>
    private void OnAddPlayer(RaidCommitUserDTO member)
    {
        if (_users?.Any(user => user.UserId == member.UserId) == true)
        {
            return;
        }

        _users?.Add(new RaidCommitUserDTO
                    {
                        UserId = member.UserId,
                        DiscordAccountId = member.DiscordAccountId,
                        Name = member.Name,
                        ParticipationPoints = member.ParticipationPoints,
                        Status = RaidParticipationStatus.Substitute,
                        ExperienceLevelDescription = member.ExperienceLevelDescription
                    });

        _isAddPlayerOverlayVisible = false;
    }

    /// <summary>
    /// Handle appointment selection change
    /// </summary>
    /// <param name="changeEventArgs">Change event args</param>
    private void OnAppointmentChanged(ChangeEventArgs changeEventArgs)
    {
        if (long.TryParse((string)changeEventArgs.Value, out var selectedId))
        {
            var appointment = _appointments?.FirstOrDefault(candidate => candidate.Id == selectedId);

            if (appointment != null)
            {
                _isCommitted = false;
                _errorMessage = null;

                LoadAppointmentData(appointment);
            }
        }
    }

    /// <summary>
    /// Get the filtered guild members for the overlay
    /// </summary>
    /// <returns>Filtered guild members not yet in the commit list</returns>
    private IEnumerable<RaidCommitUserDTO> GetFilteredGuildMembers()
    {
        if (_allGuildMembers == null)
        {
            return [];
        }

        var existingUserIds = _users?.Select(user => user.UserId).ToHashSet() ?? [];

        var filtered = _allGuildMembers.Where(guildMember => existingUserIds.Contains(guildMember.UserId) == false);

        if (string.IsNullOrWhiteSpace(_addPlayerSearchFilter) == false)
        {
            filtered = filtered.Where(guildMember => guildMember.Name != null && guildMember.Name.Contains(_addPlayerSearchFilter, StringComparison.OrdinalIgnoreCase));
        }

        return filtered;
    }

    /// <summary>
    /// Commit the raid appointment
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    private async Task OnCommitAsync()
    {
        if (_appointmentId == null || _appointmentTimeStamp == null || _isCommitting)
        {
            return;
        }

        _isCommitting = true;
        _errorMessage = null;

        try
        {
            using (var dbFactory = RepositoryFactory.CreateInstance())
            {
                SaveRegistrations(dbFactory);
                RefreshCurrentPoints(dbFactory);

                var nextAppointment = CreateNextAppointment(dbFactory);

                await DiscordBotConnector.ScheduleRaidMessageRefreshAsync(nextAppointment.ConfigurationId, nextAppointment.Deadline, nextAppointment.TimeStamp)
                                         .ConfigureAwait(false);

                AddCalendarParticipants(dbFactory);

                if (_configurationId != null)
                {
                    await MessageBuilder.RefreshMessageAsync(_configurationId.Value)
                                        .ConfigureAwait(false);
                }
            }

            _isCommitted = true;
        }
        catch (Exception ex)
        {
            _errorMessage = ex.Message;
        }
        finally
        {
            _isCommitting = false;
        }
    }

    /// <summary>
    /// Save the registrations of the committed users
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    private void SaveRegistrations(RepositoryFactory dbFactory)
    {
        foreach (var commitUser in _users)
        {
            dbFactory.GetRepository<RaidRegistrationRepository>()
                     .AddOrRefresh(obj => obj.AppointmentId == _appointmentId.Value
                                          && obj.UserId == commitUser.UserId,
                                   obj =>
                                   {
                                       if (obj.Id == 0)
                                       {
                                           obj.AppointmentId = _appointmentId.Value;
                                           obj.RegistrationTimeStamp = DateTime.Now;
                                           obj.UserId = commitUser.UserId;
                                       }

                                       obj.State = commitUser.Status switch
                                                   {
                                                       RaidParticipationStatus.Played => RegistrationState.Played,
                                                       RaidParticipationStatus.Substitute => RegistrationState.Substitute,
                                                       RaidParticipationStatus.NoShow => RegistrationState.NoShow,
                                                       RaidParticipationStatus.LateRegistration => RegistrationState.LateRegistration,
                                                       RaidParticipationStatus.Removed => RegistrationState.Removed,
                                                       _ => obj.State
                                                   };
                                       obj.Points = commitUser.Points;
                                       obj.IsRoleWishFulfilled = commitUser.IsRoleWishFulfilled;
                                   });
        }

        dbFactory.GetRepository<RaidRegistrationRepository>()
                 .RefreshRange(obj => obj.AppointmentId == _appointmentId.Value
                                      && obj.Points == null,
                               obj =>
                               {
                                   obj.Points = 0;
                                   obj.State = RegistrationState.Removed;
                               });
    }

    /// <summary>
    /// Refresh the current points of all users
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    private void RefreshCurrentPoints(RepositoryFactory dbFactory)
    {
        var dateLimit = _appointmentTimeStamp.Value.AddDays(-7 * 15);

        var users = dbFactory.GetRepository<RaidRegistrationRepository>()
                             .GetQuery()
                             .Where(obj => obj.Points != null
                                           && obj.RaidAppointment.TimeStamp > dateLimit)
                             .Select(obj => new
                                            {
                                                obj.UserId,
                                                obj.RaidAppointment.TimeStamp,
                                                obj.Points
                                            })
                             .AsEnumerable()
                             .GroupBy(obj => obj.UserId)
                             .Select(obj => new
                                            {
                                                UserId = obj.Key,
                                                Points = obj.Select(obj2 => new
                                                                            {
                                                                                obj2.TimeStamp,
                                                                                obj2.Points
                                                                            })
                                            })
                             .ToList();

        dbFactory.GetRepository<RaidCurrentUserPointsRepository>()
                 .RefreshRange(obj => true,
                               obj =>
                               {
                                   var user = users.FirstOrDefault(obj2 => obj2.UserId == obj.UserId);

                                   if (user != null)
                                   {
                                       obj.Points = user.Points.Sum(obj2 =>
                                                                    {
                                                                        var points = 0.0;

                                                                        if (obj2.Points != null)
                                                                        {
                                                                            var weekCount = (_appointmentTimeStamp.Value - obj2.TimeStamp).Days / 7;

                                                                            points = Math.Pow(10, -(weekCount - 15) / 14.6) * obj2.Points.Value;
                                                                        }

                                                                        return points;
                                                                    })
                                                    / 66.147532745646117;

                                       users.Remove(user);
                                   }
                                   else
                                   {
                                       obj.Points = 0;
                                   }
                               });

        foreach (var user in users)
        {
            dbFactory.GetRepository<RaidCurrentUserPointsRepository>()
                     .Add(new RaidCurrentUserPointsEntity
                          {
                              UserId = user.UserId,
                              Points = user.Points.Sum(obj2 =>
                                                       {
                                                           var points = 0.0;

                                                           if (obj2.Points != null)
                                                           {
                                                               var weekCount = (_appointmentTimeStamp.Value - obj2.TimeStamp).Days / 7;

                                                               points = Math.Pow(10, -(weekCount - 15) / 14.6) * obj2.Points.Value;
                                                           }

                                                           return points;
                                                       })
                                       / 66.147532745646117
                          });
        }

        dbFactory.GetRepository<RaidCurrentUserPointsRepository>()
                 .RemoveRange(obj => obj.Points <= 0.0);
    }

    /// <summary>
    /// Mark the appointment as committed and create the appointment of the next week
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    /// <returns>Next appointment</returns>
    private RaidAppointmentEntity CreateNextAppointment(RepositoryFactory dbFactory)
    {
        var nextAppointment = new RaidAppointmentEntity();

        dbFactory.GetRepository<RaidAppointmentRepository>()
                 .Refresh(obj => obj.Id == _appointmentId.Value,
                          obj =>
                          {
                              obj.IsCommitted = true;

                              nextAppointment.ConfigurationId = obj.ConfigurationId;
                              nextAppointment.TemplateId = obj.TemplateId;
                              nextAppointment.TimeStamp = obj.TimeStamp.AddDays(7);
                              nextAppointment.Deadline = obj.Deadline.AddDays(7);
                              nextAppointment.GroupCount = 1;
                          });

        dbFactory.GetRepository<RaidAppointmentRepository>()
                 .Add(nextAppointment);

        return nextAppointment;
    }

    /// <summary>
    /// Add the raid users to the matching calendar appointment
    /// </summary>
    /// <param name="dbFactory">Repository factory</param>
    private void AddCalendarParticipants(RepositoryFactory dbFactory)
    {
        var calendarAppointmentId = dbFactory.GetRepository<CalendarAppointmentRepository>()
                                             .GetQuery()
                                             .Where(obj => obj.TimeStamp == _appointmentTimeStamp.Value)
                                             .Select(obj => obj.Id)
                                             .FirstOrDefault();

        if (calendarAppointmentId > 0)
        {
            foreach (var userId in dbFactory.GetRepository<RaidRegistrationRepository>()
                                            .GetQuery()
                                            .Where(obj => obj.AppointmentId == _appointmentId.Value)
                                            .Select(obj => obj.UserId)
                                            .ToList())
            {
                dbFactory.GetRepository<CalendarAppointmentParticipantRepository>()
                         .AddOrRefresh(obj => obj.AppointmentId == calendarAppointmentId
                                              && obj.UserId == userId,
                                       obj =>
                                       {
                                           obj.AppointmentId = calendarAppointmentId;
                                           obj.UserId = userId;
                                       });
            }
        }
    }

    /// <summary>
    /// Load the user data for the given appointment
    /// </summary>
    /// <param name="appointment">Appointment to load</param>
    private void LoadAppointmentData(RaidAppointmentDTO appointment)
    {
        _appointmentId = appointment.Id;
        _configurationId = appointment.ConfigurationId;
        _appointmentTimeStamp = appointment.TimeStamp;
        _isReadOnly = appointment.IsCommitted;

        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var experienceLevels = dbFactory.GetRepository<RaidExperienceLevelRepository>()
                                            .GetQuery()
                                            .Select(obj => new RaidExperienceLevelDTO
                                                           {
                                                               Id = obj.Id,
                                                               Description = obj.Description,
                                                               Rank = obj.Rank,
                                                               ParticipationPoints = obj.ParticipationPoints
                                                           })
                                            .ToList();

            var fallbackExperienceLevel = experienceLevels.OrderByDescending(obj => obj.Rank)
                                                          .First();

            if (_isReadOnly)
            {
                _users = GetCommittedUsers(dbFactory, appointment.Id, experienceLevels, fallbackExperienceLevel);
                _allGuildMembers = null;
            }
            else
            {
                _users = GetRegisteredUsers(dbFactory, appointment, experienceLevels, fallbackExperienceLevel);
                _allGuildMembers = GetGuildMembers(dbFactory, experienceLevels, fallbackExperienceLevel);
            }
        }
    }

    #endregion // Methods

    #region ComponentBase

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusSearchInput)
        {
            _focusSearchInput = false;

            await _searchInput.FocusAsync()
                              .ConfigureAwait(false);
        }
    }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        base.OnInitialized();

        using (var dbFactory = RepositoryFactory.CreateInstance())
        {
            var now = DateTime.Now;

            _appointments = dbFactory.GetRepository<RaidAppointmentRepository>()
                                     .GetQuery()
                                     .Where(obj => obj.TimeStamp < now)
                                     .OrderByDescending(obj => obj.TimeStamp)
                                     .Take(10)
                                     .Select(obj => new RaidAppointmentDTO
                                                    {
                                                        Id = obj.Id,
                                                        ConfigurationId = obj.ConfigurationId,
                                                        TimeStamp = obj.TimeStamp,
                                                        Deadline = obj.Deadline,
                                                        IsCommitted = obj.IsCommitted
                                                    })
                                     .ToList();

            var selectedAppointment = _appointments.FirstOrDefault(appointment => appointment.IsCommitted == false)
                                          ?? _appointments.FirstOrDefault();

            if (selectedAppointment != null)
            {
                LoadAppointmentData(selectedAppointment);
            }
        }
    }

    #endregion // ComponentBase
}