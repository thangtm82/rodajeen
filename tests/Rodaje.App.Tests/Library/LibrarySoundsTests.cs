using Rodaje.App.Localization;
using Rodaje.App.Views.Library.Logic;
using Rodaje.Packages;

namespace Rodaje.App.Tests.Library;

public class LibrarySoundsTests
{
    [Fact]
    public void ElDobleClicEnSonidoLoAnadeEnElCursor()
    {
        Assert.True(LibrarySoundCommands.InsertsAtCursorOnDoubleTap(ItemKind.Sound));
        Assert.False(LibrarySoundCommands.InsertsAtCursorOnDoubleTap(ItemKind.Transition));
    }

    [Theory]
    [InlineData("en", false, "Listen", "\uE768")]
    [InlineData("en", true, "Stop", "\uE71A")]
    [InlineData("es", false, "Escuchar", "\uE768")]
    [InlineData("es", true, "Detener", "\uE71A")]
    public void LaPreescuchaMuestraElComandoCorrespondiente(string locale, bool playing, string text, string glyph)
    {
        Assert.Equal((text, glyph), LibrarySoundCommands.Preview(new UiText(locale), playing));
    }
}
