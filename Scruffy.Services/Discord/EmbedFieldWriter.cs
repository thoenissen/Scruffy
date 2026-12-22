using Discord;

namespace Scruffy.Services.Discord;

/// <summary>
/// Writes lines to an embed and starts an additional field when the maximum length of a field is reached
/// </summary>
public class EmbedFieldWriter
{
    #region Constants

    /// <summary>
    /// Maximum length of the value of a field
    /// </summary>
    private const int MaximumFieldLength = 1024;

    #endregion // Constants

    #region Fields

    /// <summary>
    /// Embed builder
    /// </summary>
    private readonly EmbedBuilder _builder;

    /// <summary>
    /// Title
    /// </summary>
    private readonly string _title;

    /// <summary>
    /// Value of the current field
    /// </summary>
    private readonly StringBuilder _value = new();

    /// <summary>
    /// Number of the current field
    /// </summary>
    private int _fieldNumber = 1;

    #endregion // Fields

    #region Constructor

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="builder">Embed builder</param>
    /// <param name="title">Title of the fields. If there is more than one field, the number of the field is appended.</param>
    public EmbedFieldWriter(EmbedBuilder builder, string title)
    {
        _builder = builder;
        _title = title;
    }

    #endregion // Constructor

    #region Methods

    /// <summary>
    /// Append a line
    /// </summary>
    /// <param name="line">Line including the line break</param>
    public void Append(string line)
    {
        if (line.Length + _value.Length > MaximumFieldLength)
        {
            _builder.AddField($"{_title} #{_fieldNumber}", _value.ToString());

            _value.Clear();
            _fieldNumber++;
        }

        _value.Append(line);
    }

    /// <summary>
    /// Add the last field, which is added even if there are no lines
    /// </summary>
    public void Complete()
    {
        _value.Append('\u200B');

        _builder.AddField(_fieldNumber > 1 ? $"{_title} #{_fieldNumber}" : _title, _value.ToString());
    }

    #endregion // Methods
}