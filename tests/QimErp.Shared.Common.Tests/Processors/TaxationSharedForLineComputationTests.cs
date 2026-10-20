using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using QimErp.Shared.Common.Entities;
using QimErp.Shared.Common.Processors;
using Xunit;

namespace QimErp.Shared.Common.Tests.Processors;

public sealed class TaxationSharedForLineComputationTests
{
    private readonly TaxationProcessor _processor = new(NullLogger<TaxationProcessor>.Instance);

    [Fact]
    public void ComputeTax_SingleRate_AppliesPercentage()
    {
        var vat = TaxationShared.ForLineComputation(Guid.NewGuid(), "VAT Output (15%)", 15m, "Sales", "VAT", 0);

        var result = _processor.ComputeTax(100m, 1, 0m, [vat]);

        result.TaxAmount.Should().Be(15.000m);
        result.IndividualTaxes.Should().ContainSingle(t => t.Id == vat.Id.ToString());
    }

    [Fact]
    public void ComputeTax_TwoRates_AreAdditiveAndKeepInputIds()
    {
        var nhil = TaxationShared.ForLineComputation(Guid.NewGuid(), "NHIL Output (2.5%)", 2.5m, "Sales", "NHIL", 0);
        var vat = TaxationShared.ForLineComputation(Guid.NewGuid(), "VAT Output (15%)", 15m, "Sales", "VAT", 1);

        var result = _processor.ComputeTax(100m, 1, 0m, [nhil, vat]);

        result.TaxAmount.Should().Be(17.500m);
        result.IndividualTaxes.Select(t => t.Id).Should()
            .Equal(nhil.Id.ToString(), vat.Id.ToString());
    }
}
