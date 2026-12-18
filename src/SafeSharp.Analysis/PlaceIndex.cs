using SafeSharp.IR;

namespace SafeSharp.Analysis;

/// <summary>
/// All places that an analysis of one method has recorded for a local. The states of the analysis say which of them
/// apply at a point. Without this, every statement would have to look at everything that is known about other locals.
/// </summary>
internal sealed class PlaceIndex
{
    private readonly Dictionary<LocalId, HashSet<Place>> _places = [];

    public void Add(LocalId local, Place place)
    {
        if (!_places.TryGetValue(local, out var places))
        {
            _places.Add(local, places = []);
        }

        places.Add(place);
    }

    public IReadOnlyCollection<Place> this[LocalId local] => _places.TryGetValue(local, out var places) ? places : [];
}
