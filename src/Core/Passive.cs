using System.Collections.Immutable;

namespace Workshop.Core;

// A project stores the complete passive model in the edit journal.
// Replaying a project never consults a mutable library or an import file.
public sealed record Passive(string Id,string Model,string A,string B,decimal Value,string Unit)
{
    public static Blueprint Definition(Edit e)
    {
        if(e.Devices is not {Length:>=1 and <=128} || e.Ports is not {Count:>=1 and <=16})
            throw new DomainError("PASSIVE_SIZE");
        var parts=ImmutableSortedDictionary.CreateBuilder<string,Part>(StringComparer.Ordinal);
        var nets=new HashSet<string>(StringComparer.Ordinal);
        foreach(var device in e.Devices)
        {
            if(device==null)throw new DomainError("INVALID_DEVICE");
            var (name,model,a,b,value,unit)=device;
            Circuit.Key(name);Circuit.Key(a);Circuit.Key(b);
            if(parts.ContainsKey(name) || a==b)throw new DomainError("INVALID_DEVICE",name);
            Shape shape=model switch
            {
                "resistor"=>Shape.Resistor,"capacitor"=>Shape.Capacitor,
                _=>throw new DomainError("MODEL_MISSING",name)
            };
            new Symbol(shape,default,Value:value,Unit:unit).Validate(ImmutableDictionary<string,Blueprint>.Empty);
            parts[name]=new(name,name,model,value,unit,[new(name+".1",a,null),new(name+".2",b,null)]);
            nets.Add(a);nets.Add(b);
        }
        var ports=e.Ports.ToImmutableSortedDictionary(p=>Circuit.Key(p.Key),p=>Circuit.Key(p.Value),StringComparer.Ordinal);
        if(!ports.Values.All(nets.Contains) || ports.Values.Distinct().Count()!=ports.Count)
            throw new DomainError("PORT_BOUNDARY");
        return new(Circuit.Key(e.Target),e.Version,Editing.Label(e.Text),Editing.Label(e.Source),
            parts.ToImmutable(),ports,[..e.Dependencies??[]],e.Target+"@"+e.Version);
    }
}
