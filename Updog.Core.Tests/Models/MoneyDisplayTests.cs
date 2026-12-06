using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class MoneyDisplayTests
{
    [Theory]
    [InlineData(12.5, '+')]
    [InlineData(-12.5, '−')]
    public void NetText_SignsNonZeroAmounts(double amount, char sign)
    {
        Assert.Equal(sign, MoneyDisplay.NetText((decimal)amount)[0]);
    }

    [Fact]
    public void NetText_LeavesZeroUnsigned()
    {
        var text = MoneyDisplay.NetText(0m);

        Assert.DoesNotContain('+', text);
        Assert.DoesNotContain('−', text);
    }
}
