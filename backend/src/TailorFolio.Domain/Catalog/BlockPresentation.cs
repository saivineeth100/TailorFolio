using System.Text.Json.Serialization;

namespace TailorFolio.Domain.Catalog;

[JsonConverter(typeof(JsonStringEnumConverter<BlockPresentation>))]
public enum BlockPresentation
{
    Record, Timeline, RuledBlock, DisplayHeading, WrappingRow, SpacedRow, Stack, DateRow, Tag
}
