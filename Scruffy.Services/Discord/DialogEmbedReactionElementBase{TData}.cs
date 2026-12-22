using Discord;

using Scruffy.Services.Core.Exceptions;
using Scruffy.Services.Core.Localization;

namespace Scruffy.Services.Discord;

/// <summary>
/// Dialog element with reactions
/// </summary>
/// <typeparam name="TData">Type of the result</typeparam>
public abstract class DialogEmbedReactionElementBase<TData> : DialogElementBase<TData>
{
    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="localizationService">Localization service</param>
    protected DialogEmbedReactionElementBase(LocalizationService localizationService)
        : base(localizationService)
    {
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Returns the reactions which should be added to the message
    /// </summary>
    /// <returns>Reactions</returns>
    public virtual IReadOnlyList<ReactionData<TData>> GetReactions()
    {
        return null;
    }

    /// <summary>
    /// Editing the embedded message
    /// </summary>
    /// <param name="builder">Builder</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public virtual Task EditMessage(EmbedBuilder builder)
    {
        return Task.CompletedTask;
    }

    /// <summary>
    /// Returns the title of the commands
    /// </summary>
    /// <returns>Commands</returns>
    protected abstract string GetCommandTitle();

    /// <summary>
    /// Default case if none of the given reactions is used
    /// </summary>
    /// <returns>Result</returns>
    protected abstract TData DefaultFunc();

    /// <summary>
    /// Executes the function of the reaction selected by the user
    /// </summary>
    /// <param name="reactions">Available reactions</param>
    /// <param name="userReaction">Reaction of the user</param>
    /// <returns>Result of the selected reaction or the default result</returns>
    private async Task<TData> HandleReaction(IReadOnlyList<ReactionData<TData>> reactions, IReaction userReaction)
    {
        if (reactions?.Count > 0)
        {
            foreach (var reaction in reactions)
            {
                if (reaction.Emote.Name == userReaction.Emote.Name)
                {
                    return await reaction.Func().ConfigureAwait(false);
                }
            }
        }

        return DefaultFunc();
    }

    #endregion // Methods

    #region DialogElementBase

    /// <inheritdoc/>
    public override async Task<TData> Run()
    {
        var builder = new EmbedBuilder();

        await EditMessage(builder).ConfigureAwait(false);

        var reactions = GetReactions();

        if (reactions?.Count > 0)
        {
            var commands = new StringBuilder();

            foreach (var reaction in reactions)
            {
                commands.AppendLine(reaction.CommandText);
            }

            builder.AddField(GetCommandTitle(), commands.ToString());
        }

        var currentBotMessage = await CommandContext.SendMessageAsync(embed: builder.Build())
                                                    .ConfigureAwait(false);

        DialogContext.Messages.Add(currentBotMessage);

        var userReactionTask = CommandContext.Interactivity
                                             .WaitForReactionAsync(currentBotMessage, CommandContext.User);

        if (reactions?.Count > 0)
        {
            foreach (var reaction in reactions)
            {
                await currentBotMessage.AddReactionAsync(reaction.Emote).ConfigureAwait(false);
            }
        }

        var userReaction = await userReactionTask.ConfigureAwait(false);

        if (userReaction != null)
        {
            return await HandleReaction(reactions, userReaction).ConfigureAwait(false);
        }

        throw new ScruffyTimeoutException();
    }

    #endregion // DialogElementBase
}