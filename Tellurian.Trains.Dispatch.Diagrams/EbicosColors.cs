using Tellurian.Trains.Models.Diagrams;

namespace Tellurian.Trains.Dispatch.Diagrams;

// The symbol colours of EBICOS (Trafikverket TRVINFRA-00305 §6.1), in the shades the Yard Controller uses.
internal static class EbicosColors
{
    public const string Background = "#1A1A1A";
    public const string Frame = "#707070";
    public const string Text = "#FFFFFF";
    private const string Grey = "#969696";
    private const string Green = "#008000";
    private const string Red = "#FF0000";
    private const string Yellow = "#FFFF00";

    // The colour of the minutes a train is ahead of schedule, on time or behind it.
    public static string OfDelay(int minutesLate) => minutesLate switch
    {
        > 0 => Yellow,
        < 0 => Red,
        _ => Green,
    };

    extension(SectionState state)
    {
        public string Color => state switch
        {
            SectionState.Occupied => Red,
            SectionState.Reserved => Green,
            _ => Grey,
        };
    }
}
