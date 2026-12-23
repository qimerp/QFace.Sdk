using System.Text.Json;
using FluentAssertions;
using QimErp.Shared.Common.Entities.Helpers;
using Xunit;

namespace QimErp.Shared.Common.Tests.Entities;

public class JsonColumnValueTests
{
    [Fact]
    public void Contact_information_loads_from_its_stored_json()
    {
        const string stored = """{"Email":"accounts@example.invalid","PhoneNumber":"233200000000"}""";

        var contact = JsonSerializer.Deserialize<ContactInformation>(stored)!;

        contact.Email.Should().Be("accounts@example.invalid");
        contact.PhoneNumber.Should().Be("233200000000");
        JsonSerializer.Serialize(contact).Should().Be(stored);
    }

    [Fact]
    public void Note_loads_from_its_stored_json_and_keeps_an_empty_side_empty()
    {
        const string stored = """{"Internal":"Pay on Fridays","External":null}""";

        var note = JsonSerializer.Deserialize<Note>(stored)!;

        note.Internal.Should().Be("Pay on Fridays");
        note.External.Should().BeNull();
        JsonSerializer.Serialize(note).Should().Be(stored);
    }
}
