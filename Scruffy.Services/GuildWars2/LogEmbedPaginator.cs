using Discord;

namespace Scruffy.Services.GuildWars2;

/// <summary>
/// Distributes lines over embed fields and embeds, so that the Discord limits are not exceeded
/// </summary>
public class LogEmbedPaginator
{
    #region Constants

    /// <summary>
    /// Maximum length of a field
    /// </summary>
    private const int MaximumFieldLength = 1024;

    /// <summary>
    /// Length at which a new embed is started
    /// </summary>
    private const int MaximumEmbedLength = 5376;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Creates an embed without fields
    /// </summary>
    private readonly Func<EmbedBuilder> _createEmbed;

    /// <summary>
    /// Embeds
    /// </summary>
    private readonly List<EmbedBuilder> _embeds;

    /// <summary>
    /// Content of the current field
    /// </summary>
    private readonly StringBuilder _field = new();

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="createEmbed">Creates an embed without fields</param>
    public LogEmbedPaginator(Func<EmbedBuilder> createEmbed)
    {
        _createEmbed = createEmbed;
        _embeds = [createEmbed()];
    }

    #endregion // Constructor

    #region Properties

    /// <summary>
    /// All embeds, without the lines of a field that is not completed
    /// </summary>
    public IReadOnlyList<EmbedBuilder> Embeds => _embeds;

    #endregion // Properties

    #region Methods

    /// <summary>
    /// Adds a line to the current field and completes the field before, if there is not enough space left
    /// </summary>
    /// <param name="fieldName">Name of the current field</param>
    /// <param name="line">Line</param>
    /// <returns>Has the current field been completed to start a new one?</returns>
    public bool AddLine(string fieldName, string line)
    {
        var isFieldFull = line.Length + _field.Length >= MaximumFieldLength;

        if (isFieldFull)
        {
            CompleteField(fieldName);
        }

        _field.AppendLine(line);

        return isFieldFull;
    }

    /// <summary>
    /// Adds the current field to the embed and starts a new embed before, if there is not enough space left
    /// </summary>
    /// <param name="fieldName">Name of the field</param>
    public void CompleteField(string fieldName)
    {
        if (_embeds[^1].Length + _field.Length >= MaximumEmbedLength)
        {
            _embeds.Add(_createEmbed());
        }

        _embeds[^1].AddField(fieldName, _field.ToString());
        _field.Clear();
    }

    #endregion // Methods
}