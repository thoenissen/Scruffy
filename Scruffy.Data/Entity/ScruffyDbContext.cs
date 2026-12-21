using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

using Scruffy.Data.Entity.Keyless;
using Scruffy.Data.Entity.Tables.Calendar;
using Scruffy.Data.Entity.Tables.CoreData;
using Scruffy.Data.Entity.Tables.Developer;
using Scruffy.Data.Entity.Tables.Discord;
using Scruffy.Data.Entity.Tables.General;
using Scruffy.Data.Entity.Tables.Guild;
using Scruffy.Data.Entity.Tables.GuildWars2.Account;
using Scruffy.Data.Entity.Tables.GuildWars2.DpsReports;
using Scruffy.Data.Entity.Tables.GuildWars2.GameData;
using Scruffy.Data.Entity.Tables.GuildWars2.Guild;
using Scruffy.Data.Entity.Tables.LookingForGroup;
using Scruffy.Data.Entity.Tables.Raid;
using Scruffy.Data.Entity.Tables.Reminder;
using Scruffy.Data.Entity.Tables.Statistics;
using Scruffy.Data.Entity.Tables.Web;

namespace Scruffy.Data.Entity;

/// <summary>
/// Accessing the database of the discord bot
/// </summary>
public class ScruffyDbContext : IdentityDbContext<UserEntity, RoleEntity, long, UserClaimEntity, UserRoleEntity, UserLoginEntity, RoleClaimEntity, UserTokenEntity>
{
    #region Fields

    /// <summary>
    /// Connection string
    /// </summary>
    private static string _connectionString;

    #endregion // Fields

    #region Properties

    /// <summary>
    /// Connection string
    /// </summary>
    public string ConnectionString => _connectionString;

    /// <summary>
    /// Last error
    /// </summary>
    public Exception LastError { get; set; }

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Configure the core data entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureCoreData(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CoreConfigurationEntity>();
        modelBuilder.Entity<UserEntity>()
                    .ToTable("Users");
        modelBuilder.Entity<ServerConfigurationEntity>();

        modelBuilder.Entity<UserEntity>()
                    .HasMany(obj => obj.RaidRegistrations)
                    .WithOne(obj => obj.User)
                    .HasForeignKey(obj => obj.UserId)
                    .IsRequired();

        modelBuilder.Entity<UserEntity>()
                    .HasMany(obj => obj.RaidUserRoles)
                    .WithOne(obj => obj.User)
                    .HasForeignKey(obj => obj.UserId)
                    .IsRequired();

        modelBuilder.Entity<UserEntity>()
                    .HasMany(obj => obj.GuildWarsAccounts)
                    .WithOne(obj => obj.User)
                    .HasForeignKey(obj => obj.UserId)
                    .IsRequired();

        modelBuilder.Entity<UserEntity>()
                    .HasMany(obj => obj.DiscordAccounts)
                    .WithOne(obj => obj.User)
                    .HasForeignKey(obj => obj.UserId)
                    .IsRequired();
    }

    /// <summary>
    /// Configure the Discord entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureDiscord(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DiscordAccountEntity>();
        modelBuilder.Entity<BlockedDiscordChannelEntity>();
        modelBuilder.Entity<DiscordHistoricAccountRoleAssignmentEntity>();
        modelBuilder.Entity<DiscordServerMemberEntity>();
        modelBuilder.Entity<DiscordServerChannelEntity>();

        modelBuilder.Entity<DiscordAccountEntity>()
                    .HasMany(obj => obj.Members)
                    .WithOne(obj => obj.Account)
                    .HasForeignKey(obj => obj.AccountId)
                    .IsRequired();

        modelBuilder.Entity<DiscordAccountEntity>()
                    .HasMany(obj => obj.OneTimeReminders)
                    .WithOne(obj => obj.DiscordAccount)
                    .HasForeignKey(obj => obj.DiscordAccountId)
                    .IsRequired();

        modelBuilder.Entity<BlockedDiscordChannelEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.ServerId,
                                       obj.ChannelId
                                   });

        modelBuilder.Entity<DiscordHistoricAccountRoleAssignmentEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.Date,
                                       obj.ServerId,
                                       obj.RoleId,
                                       obj.AccountId
                                   });

        modelBuilder.Entity<DiscordServerMemberEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.ServerId,
                                       obj.AccountId
                                   });

        modelBuilder.Entity<DiscordServerChannelEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.ServerId,
                                       obj.ChannelId
                                   });
    }

    /// <summary>
    /// Configure the raid entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureRaid(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RaidAppointmentEntity>();
        modelBuilder.Entity<RaidDayConfigurationEntity>();
        modelBuilder.Entity<RaidExperienceAssignmentEntity>();
        modelBuilder.Entity<RaidExperienceLevelEntity>();
        modelBuilder.Entity<RaidRegistrationEntity>();
        modelBuilder.Entity<RaidRegistrationRoleAssignmentEntity>();
        modelBuilder.Entity<RaidRoleEntity>();
        modelBuilder.Entity<RaidUserRoleEntity>();
        modelBuilder.Entity<RaidDayTemplateEntity>();
        modelBuilder.Entity<RaidCurrentUserPointsEntity>();
        modelBuilder.Entity<RaidSpecialRoleEntity>();
        modelBuilder.Entity<RaidUserSpecialRoleEntity>();

        modelBuilder.Entity<RaidExperienceAssignmentEntity>()
                    .HasKey(obj => new
                                   {
                                       ConfigurationId = obj.TemplateId,
                                       obj.ExperienceLevelId
                                   });

        modelBuilder.Entity<RaidUserRoleEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.UserId,
                                       obj.RoleId
                                   });

        modelBuilder.Entity<RaidUserSpecialRoleEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.UserId,
                                       obj.SpecialRoleId
                                   });

        modelBuilder.Entity<RaidAppointmentEntity>()
                    .HasMany(obj => obj.RaidRegistrations)
                    .WithOne(obj => obj.RaidAppointment)
                    .HasForeignKey(obj => obj.AppointmentId)
                    .IsRequired();

        modelBuilder.Entity<RaidDayConfigurationEntity>()
                    .HasMany(obj => obj.RaidAppointments)
                    .WithOne(obj => obj.RaidDayConfiguration)
                    .HasForeignKey(obj => obj.ConfigurationId)
                    .IsRequired();

        modelBuilder.Entity<RaidExperienceLevelEntity>()
                    .HasMany(obj => obj.InferiorRaidExperienceLevels)
                    .WithOne(obj => obj.SuperiorRaidExperienceLevel)
                    .HasForeignKey(obj => obj.SuperiorExperienceLevelId);

        modelBuilder.Entity<RaidExperienceLevelEntity>()
                    .HasMany(obj => obj.RaidExperienceAssignments)
                    .WithOne(obj => obj.RaidExperienceLevel)
                    .HasForeignKey(obj => obj.ExperienceLevelId)
                    .IsRequired();

        modelBuilder.Entity<RaidExperienceLevelEntity>()
                    .HasMany(obj => obj.Users)
                    .WithOne(obj => obj.RaidExperienceLevel)
                    .HasForeignKey(obj => obj.RaidExperienceLevelId);

        modelBuilder.Entity<RaidRegistrationEntity>()
                    .HasMany(obj => obj.RaidRegistrationRoleAssignments)
                    .WithOne(obj => obj.RaidRegistration)
                    .HasForeignKey(obj => obj.RegistrationId)
                    .IsRequired();

        modelBuilder.Entity<RaidDayTemplateEntity>()
                    .HasMany(obj => obj.RaidAppointments)
                    .WithOne(obj => obj.RaidDayTemplate)
                    .HasForeignKey(obj => obj.TemplateId);

        modelBuilder.Entity<RaidDayTemplateEntity>()
                    .HasMany(obj => obj.RaidExperienceAssignments)
                    .WithOne(obj => obj.RaidDayTemplate)
                    .HasForeignKey(obj => obj.TemplateId);

        modelBuilder.Entity<RaidAppointmentLineUpSquadEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AppointmentId,
                                       obj.GroupNumber
                                   });
    }

    /// <summary>
    /// Configure the calendar entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureCalendar(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CalendarAppointmentEntity>();
        modelBuilder.Entity<CalendarAppointmentTemplateEntity>();
        modelBuilder.Entity<CalendarAppointmentScheduleEntity>();
        modelBuilder.Entity<CalendarAppointmentParticipantEntity>();

        modelBuilder.Entity<CalendarAppointmentParticipantEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AppointmentId,
                                       obj.UserId
                                   });

        modelBuilder.Entity<CalendarAppointmentTemplateEntity>()
                    .HasMany(obj => obj.CalendarAppointments)
                    .WithOne(obj => obj.CalendarAppointmentTemplate)
                    .HasForeignKey(obj => obj.CalendarAppointmentTemplateId);

        modelBuilder.Entity<CalendarAppointmentTemplateEntity>()
                    .HasMany(obj => obj.CalendarAppointmentSchedules)
                    .WithOne(obj => obj.CalendarAppointmentTemplate)
                    .HasForeignKey(obj => obj.CalendarAppointmentTemplateId);

        modelBuilder.Entity<CalendarAppointmentEntity>()
                    .HasMany(obj => obj.CalendarAppointmentParticipants)
                    .WithOne(obj => obj.CalendarAppointment)
                    .HasForeignKey(obj => obj.AppointmentId);
    }

    /// <summary>
    /// Configure the guild entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureGuild(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GuildEntity>();
        modelBuilder.Entity<GuildLogEntryEntity>();
        modelBuilder.Entity<GuildSpecialRankConfigurationEntity>();
        modelBuilder.Entity<GuildSpecialRankPointsEntity>();
        modelBuilder.Entity<GuildSpecialRankProtocolEntryEntity>();
        modelBuilder.Entity<GuildSpecialRankRoleAssignmentEntity>();
        modelBuilder.Entity<GuildSpecialRankIgnoreRoleAssignmentEntity>();
        modelBuilder.Entity<GuildChannelConfigurationEntity>();
        modelBuilder.Entity<GuildRankEntity>();
        modelBuilder.Entity<GuildRankCurrentPointsEntity>();
        modelBuilder.Entity<GuildDiscordActivityPointsAssignmentEntity>();
        modelBuilder.Entity<GuildDonationEntity>();
        modelBuilder.Entity<GuildUserConfigurationEntity>();
        modelBuilder.Entity<GuildDiscordRoleEntity>();
        modelBuilder.Entity<GuildRankNotificationEntity>();

        modelBuilder.Entity<GuildLogEntryEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.Id
                                   });

        modelBuilder.Entity<GuildChannelConfigurationEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.Type
                                   });

        modelBuilder.Entity<GuildRankNotificationEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.UserId,
                                       obj.Type
                                   });

        modelBuilder.Entity<GuildEntity>()
                    .HasMany(obj => obj.GuildLogEntries)
                    .WithOne(obj => obj.Guild)
                    .HasForeignKey(obj => obj.GuildId);

        modelBuilder.Entity<GuildSpecialRankConfigurationEntity>()
                    .HasMany(obj => obj.GuildSpecialRankPoints)
                    .WithOne(obj => obj.GuildSpecialRankConfiguration)
                    .HasForeignKey(obj => obj.ConfigurationId);

        modelBuilder.Entity<GuildSpecialRankConfigurationEntity>()
                    .HasMany(obj => obj.GuildSpecialRankProtocolEntries)
                    .WithOne(obj => obj.GuildSpecialRankConfiguration)
                    .HasForeignKey(obj => obj.ConfigurationId);

        modelBuilder.Entity<GuildSpecialRankConfigurationEntity>()
                    .HasMany(obj => obj.GuildSpecialRankRoleAssignments)
                    .WithOne(obj => obj.GuildSpecialRankConfiguration)
                    .HasForeignKey(obj => obj.ConfigurationId);

        modelBuilder.Entity<GuildSpecialRankConfigurationEntity>()
                    .HasMany(obj => obj.GuildSpecialRankIgnoreRoleAssignments)
                    .WithOne(obj => obj.GuildSpecialRankConfiguration)
                    .HasForeignKey(obj => obj.ConfigurationId);

        modelBuilder.Entity<GuildSpecialRankPointsEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.ConfigurationId,
                                       obj.UserId
                                   });

        modelBuilder.Entity<GuildSpecialRankRoleAssignmentEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.ConfigurationId,
                                       obj.DiscordRoleId
                                   });

        modelBuilder.Entity<GuildSpecialRankIgnoreRoleAssignmentEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.ConfigurationId,
                                       obj.DiscordRoleId
                                   });

        modelBuilder.Entity<GuildRankCurrentPointsEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.UserId,
                                       obj.Date,
                                       obj.Type
                                   });

        modelBuilder.Entity<GuildDiscordActivityPointsAssignmentEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.Type,
                                       obj.RoleId
                                   });

        modelBuilder.Entity<GuildDonationEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.LogEntryId
                                   });

        modelBuilder.Entity<GuildUserConfigurationEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.UserId
                                   });

        modelBuilder.Entity<GuildDiscordRoleEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.RoleId
                                   });
    }

    /// <summary>
    /// Configure the Guild Wars 2 entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureGuildWars2(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GuildWarsAccountEntity>();
        modelBuilder.Entity<GuildWarsAccountDailyLoginCheckEntity>();
        modelBuilder.Entity<GuildWarsAccountAchievementEntity>();
        modelBuilder.Entity<GuildWarsAccountAchievementBitEntity>();
        modelBuilder.Entity<GuildWarsWorldEntity>();
        modelBuilder.Entity<GuildWarsItemEntity>();
        modelBuilder.Entity<GuildWarsItemGuildUpgradeConversionEntity>();
        modelBuilder.Entity<GuildWarsAchievementEntity>();
        modelBuilder.Entity<GuildWarsAchievementFlagEntity>();
        modelBuilder.Entity<GuildWarsAchievementPrerequisiteEntity>();
        modelBuilder.Entity<GuildWarsAchievementBitEntity>();
        modelBuilder.Entity<GuildWarsAchievementRewardEntity>();
        modelBuilder.Entity<GuildWarsAchievementTierEntity>();
        modelBuilder.Entity<GuildWarsGuildHistoricMemberEntity>();
        modelBuilder.Entity<GuildWarsAccountRankingDataEntity>();
        modelBuilder.Entity<GuildWarsAccountRankingGuildDataEntity>();
        modelBuilder.Entity<GuildWarsAccountHistoricCharacterEntity>();
        modelBuilder.Entity<GuildWarsCustomRecipeEntryEntity>();
        modelBuilder.Entity<GuildRankAssignmentEntity>();

        ConfigureGuildWars2Accounts(modelBuilder);
        ConfigureGuildWars2GameData(modelBuilder);

        modelBuilder.Entity<GuildWarsGuildHistoricMemberEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.Date,
                                       obj.GuildId,
                                       obj.Name
                                   });

        modelBuilder.Entity<GuildRankAssignmentEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.GuildId,
                                       obj.UserId
                                   });
    }

    /// <summary>
    /// Configure the Guild Wars 2 account entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureGuildWars2Accounts(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GuildWarsAccountDailyLoginCheckEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.Name,
                                       obj.Date
                                   });

        modelBuilder.Entity<GuildWarsAccountAchievementEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AccountName,
                                       obj.AchievementId
                                   });

        modelBuilder.Entity<GuildWarsAccountAchievementEntity>()
                    .HasMany(obj => obj.GuildWarsAccountAchievementBits)
                    .WithOne(obj => obj.GuildWarsAccountAchievement)
                    .HasForeignKey(obj => new
                                          {
                                              obj.AccountName,
                                              obj.AchievementId
                                          });

        modelBuilder.Entity<GuildWarsAccountAchievementBitEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AccountName,
                                       obj.AchievementId,
                                       obj.Bit
                                   });

        modelBuilder.Entity<GuildWarsAccountAchievementBitEntity>()
                    .HasOne(obj => obj.GuildWarsAccountAchievement)
                    .WithMany(obj => obj.GuildWarsAccountAchievementBits)
                    .HasForeignKey(obj => new
                                          {
                                              obj.AccountName,
                                              obj.AchievementId
                                          });

        modelBuilder.Entity<GuildWarsAccountRankingDataEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AccountName,
                                       obj.Date
                                   });

        modelBuilder.Entity<GuildWarsAccountRankingGuildDataEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AccountName,
                                       obj.GuildId,
                                       obj.Date
                                   });

        modelBuilder.Entity<GuildWarsAccountHistoricCharacterEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.Date,
                                       obj.AccountName,
                                       obj.CharacterName
                                   });
    }

    /// <summary>
    /// Configure the Guild Wars 2 game data entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureGuildWars2GameData(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<GuildWarsItemGuildUpgradeConversionEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.ItemId,
                                       obj.UpgradeId
                                   });

        modelBuilder.Entity<GuildWarsAchievementFlagEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AchievementId,
                                       obj.Flag
                                   });

        modelBuilder.Entity<GuildWarsAchievementPrerequisiteEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AchievementId,
                                       obj.Id
                                   });

        modelBuilder.Entity<GuildWarsAchievementBitEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AchievementId,
                                       obj.Bit
                                   });

        modelBuilder.Entity<GuildWarsAchievementRewardEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AchievementId,
                                       obj.Counter
                                   });

        modelBuilder.Entity<GuildWarsAchievementTierEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AchievementId,
                                       obj.Counter
                                   });

        modelBuilder.Entity<GuildWarsCustomRecipeEntryEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.ItemId,
                                       obj.IngredientItemId
                                   });
    }

    /// <summary>
    /// Configure the DPS report entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureDpsReports(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserDpsReportsConfigurationEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.UserId
                                   });

        modelBuilder.Entity<DpsReportEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.UserId,
                                       obj.Id
                                   });
        modelBuilder.Entity<DpsReportEntity>()
                    .HasIndex(obj => new
                                     {
                                         obj.UserId,
                                         obj.UploadTime
                                     },
                              "IX_UserId_UploadTime");
        modelBuilder.Entity<DpsReportEntity>()
                    .HasIndex(obj => new
                                     {
                                         obj.UserId,
                                         obj.EncounterTime
                                     },
                              "IX_UserId_EncounterTime");
    }

    /// <summary>
    /// Configure the statistics entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureStatistics(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DiscordMessageEntity>();
        modelBuilder.Entity<DiscordVoiceTimeSpanEntity>();
        modelBuilder.Entity<DiscordIgnoreChannelEntity>();

        modelBuilder.Entity<DiscordMessageEntity>()
                    .HasKey(obj => new
                                   {
                                       ServerId = obj.DiscordServerId,
                                       ChannelId = obj.DiscordChannelId,
                                       MessageId = obj.DiscordMessageId
                                   });

        modelBuilder.Entity<DiscordVoiceTimeSpanEntity>()
                    .HasKey(obj => new
                                   {
                                       ServerId = obj.DiscordServerId,
                                       ChannelId = obj.DiscordChannelId,
                                       UserId = obj.DiscordAccountId,
                                       obj.StartTimeStamp
                                   });

        modelBuilder.Entity<DiscordIgnoreChannelEntity>()
                    .HasKey(obj => new
                                   {
                                       ServerId = obj.DiscordServerId,
                                       ChannelId = obj.DiscordChannelId
                                   });
    }

    /// <summary>
    /// Configure the web entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureWeb(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RoleClaimEntity>()
                    .ToTable("RoleClaims");

        modelBuilder.Entity<RoleEntity>()
                    .ToTable("Roles");

        modelBuilder.Entity<UserClaimEntity>()
                    .ToTable("UserClaims");

        modelBuilder.Entity<UserLoginEntity>()
                    .ToTable("UserLogins");

        modelBuilder.Entity<UserRoleEntity>()
                    .ToTable("UserRoles");

        modelBuilder.Entity<UserTokenEntity>()
                    .ToTable("UserTokens");
    }

    /// <summary>
    /// Configure the looking for group entities
    /// </summary>
    /// <param name="modelBuilder">Model builder</param>
    private static void ConfigureLookingForGroup(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LookingForGroupAppointmentEntity>();
        modelBuilder.Entity<LookingForGroupParticipantEntity>();
        modelBuilder.Entity<LookingForGroupParticipantEntity>()
                    .HasKey(obj => new
                                   {
                                       obj.AppointmentId,
                                       obj.UserId
                                   });

        modelBuilder.Entity<LookingForGroupAppointmentEntity>()
                    .HasMany(obj => obj.Participants)
                    .WithOne(obj => obj.Appointment)
                    .HasForeignKey(obj => obj.AppointmentId)
                    .IsRequired();
    }

    #endregion // Methods

    #region DbContext

    /// <inheritdoc/>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        if (_connectionString == null)
        {
            var connectionStringBuilder = new SqlConnectionStringBuilder
                                          {
                                              ApplicationName = "Scruffy.Bot",
                                              DataSource = Environment.GetEnvironmentVariable("SCRUFFY_DB_DATA_SOURCE"),
                                              InitialCatalog = Environment.GetEnvironmentVariable("SCRUFFY_DB_CATALOG"),
                                              MultipleActiveResultSets = false,
                                              IntegratedSecurity = false,
                                              UserID = Environment.GetEnvironmentVariable("SCRUFFY_DB_USER"),
                                              Password = Environment.GetEnvironmentVariable("SCRUFFY_DB_PASSWORD"),
                                              TrustServerCertificate = true
                                          };
            _connectionString = connectionStringBuilder.ConnectionString;
        }

        optionsBuilder.UseSqlServer(ConnectionString);
#if DEBUG
        optionsBuilder.LogTo(message => System.Diagnostics.Debug.WriteLine(message));
#endif
        base.OnConfiguring(optionsBuilder);
    }

    /// <inheritdoc/>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        ConfigureCoreData(modelBuilder);
        ConfigureDiscord(modelBuilder);

        // General
        modelBuilder.Entity<LogEntryEntity>();

        ConfigureRaid(modelBuilder);

        // Reminder
        modelBuilder.Entity<OneTimeReminderEntity>();
        modelBuilder.Entity<WeeklyReminderEntity>();

        ConfigureCalendar(modelBuilder);
        ConfigureGuild(modelBuilder);
        ConfigureGuildWars2(modelBuilder);
        ConfigureDpsReports(modelBuilder);
        ConfigureStatistics(modelBuilder);

        // Developer
        modelBuilder.Entity<GitHubCommitEntity>();

        modelBuilder.Entity<GitHubCommitEntity>()
                    .HasKey(obj => obj.Sha);

        ConfigureWeb(modelBuilder);
        ConfigureLookingForGroup(modelBuilder);

        // Keyless
        modelBuilder.Entity<DateValue>(eb =>
                                       {
                                           eb.HasNoKey();
                                           eb.ToTable("__Unmapped_Query_Type_DateValue__", table => table.ExcludeFromMigrations());
                                       });

        // Disabling cascade on delete
        foreach (var foreignKey in modelBuilder.Model
                                               .GetEntityTypes()
                                               .SelectMany(obj => obj.GetForeignKeys())
                                               .Where(obj => obj.IsOwnership == false && obj.DeleteBehavior == DeleteBehavior.Cascade))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }

    #endregion // DbContext
}