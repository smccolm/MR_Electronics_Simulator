using Workshop.Core;

namespace Workshop.Catalogue;

// Preserve electrical identity through the sheet's resolver. The optional
// source and probes describe a test fixture, not members of the new block.
public static class DrawingExport
{
    public static Model Capture(Circuit circuit)
    {
        var page=circuit.Drawing;
        if(page.Symbols.Values.Any(s=>s.Shape is Shape.Block or Shape.Missing or Shape.Bus or Shape.Diode or Shape.Switch or Shape.Nand or Shape.And or Shape.Or or Shape.Xor or Shape.Supply))
            throw new DomainError("USE_FLAT_RC_DRAWING");
        var network=Network.Resolve(circuit);
        var sources=network.Devices.Where(d=>d.Model=="step").ToArray();
        if(sources.Length>1 || sources.Any(d=>d.B!=network.Ground))throw new DomainError("SOURCE_RETURN");
        var members=network.Devices.Where(d=>d.Model is "resistor" or "capacitor").ToArray();
        if(members.Length==0)throw new DomainError("NO_PASSIVE_DEVICES");
        var nets=members.SelectMany(d=>new[]{d.A,d.B}).ToHashSet();
        var names=new Dictionary<string,string>();
        void Expose(string? net,string port)
        {
            if(net==null)return;
            if(!nets.Contains(net))throw new DomainError("UNCONNECTED_PORT",port);
            if(names.TryGetValue(net,out var label) && label==port)return;
            if(names.ContainsValue(port) || !names.TryAdd(net,port))throw new DomainError("AMBIGUOUS_PORT",port);
        }
        foreach(var (id,symbol) in page.Symbols)
            if(symbol.Shape==Shape.Label)Expose(network.Nets[id+".1"],symbol.Name!);
        void Default(string? net,string port)
        {
            if(net!=null && !names.ContainsKey(net))Expose(net,port);
        }
        Default(network.Ground,"GND");
        Default(sources.FirstOrDefault()?.A??network.A,"IN");
        Default(network.B,"OUT");
        if(names.Count<2)throw new DomainError("LABEL_AT_LEAST_TWO_NETS");
        string[] ports=[..names.Values.Order(StringComparer.Ordinal)];
        int i=0;
        foreach(var net in nets.Order(StringComparer.Ordinal))
        {
            if(names.ContainsKey(net))continue;
            string id;
            do{id="Net"+(++i);}while(names.ContainsValue(id));
            names[net]=id;
        }
        return new([..members.Select(d=>new Passive(d.Id,d.Model,names[d.A],names[d.B],
            d.Value,d.Model=="resistor"?"ohm":"uF"))],ports);
    }
}
