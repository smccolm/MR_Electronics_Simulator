using System.Diagnostics;
using Workshop.Catalogue;
using Workshop.Projects;

// Stream deterministic manifests through the production validator, card builder,
// SQLite writer and paged reader. No 100,000-file checkout or network access.
var source=Starters.All["Divider@1"];
using var storage=new Scratch();
for(int trial=1;trial<=3;trial++)
foreach(int size in new[]{1000,10000,100000})
{
    var shelf=new Shelf(storage.Root);
    Manifest Item(int i)=>source with {Info=source.Info with
    {
        Title="Low pass stage "+i,Id="Cell"+i,
        Tags=["demo","batch"+i%100,"cell"+i],Credit=new(Origin:i%2==0?"original":"adapted")
    }};
    IEnumerable<Card> Stream()
    {
        for(int i=0;i<size;i++)yield return Card.From(Item(i).Validate());
    }
    double Time(Action action)
    {
        var start=Stopwatch.GetTimestamp();
        action();
        return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }
    void Build()
    {
        if(SearchIndex.Build(shelf.IndexPath,Stream())!=size)throw new Exception("Row count");
    }
    var filter=new Filter(Tag:"cell"+(size-1),Component:"resistor",MinV:1,MaxV:5,Origin:"adapted");
    void Query()
    {
        var row=shelf.Search(filter).Single();
        if(row.Key!="Cell"+(size-1)+"@1")throw new Exception("Wrong card");
    }
    var build=Time(Build);
    long bytes=new FileInfo(shelf.IndexPath).Length;
    var cold=Time(Query);
    var times=Enumerable.Range(0,50).Select(_=>Time(Query)).Order().ToArray();
    var batch=shelf.Search(new(Tag:"batch1",Limit:6));
    int views=0;
    var lazy=Time(()=>{
        foreach(var card in batch)
        {
            int i=int.Parse(card.Key[4..^2]);
            if(Preview.Draw(Item(i)).Length<5)throw new Exception("Missing thumbnail");
            views++;
        }
    });
    if(views!=6 || shelf.Search(filter with {Origin="original"}).Length!=0)throw new Exception("Page or provenance");
    File.WriteAllText(shelf.IndexPath,"broken index");
    try{SearchIndex.Find(shelf.IndexPath,filter);throw new Exception("Corruption ignored");}
    catch(Microsoft.Data.Sqlite.SqliteException){}
    var rebuild=Time(Build);
    Query();
    Console.WriteLine(FormattableString.Invariant($"LIBRARY_BENCH trial={trial} rows={size} build_ms={build:F1} rate={1000*size/build:F0} bytes={bytes} cold_ms={cold:F3} warm_median_ms={times[24]:F3} warm_p95_ms={times[47]:F3} six_previews_ms={lazy:F3} rebuild_ms={rebuild:F1}"));
}

sealed class Scratch : IDisposable
{
    public string Root {get;}=Directory.CreateTempSubdirectory().FullName;
    public void Dispose()=>Directory.Delete(Root,true);
}
