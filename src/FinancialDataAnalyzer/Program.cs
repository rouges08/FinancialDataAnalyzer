using System.Text;
using FinancialDataAnalyzer.Models;
using FinancialDataAnalyzer.Runners;
using FinancialDataAnalyzer.Services;
using FinancialDataAnalyzer.UI;

// Punto di ingresso: crea le dipendenze (iniezione manuale, senza librerie) e avvia il menu.
// Le istruzioni di primo livello con "await" generano un Main asincrono: nessun .Result o .Wait().
Console.OutputEncoding = Encoding.UTF8;

var settings = new AppSettings();
var loader = new SeriesLoader(new CsvSeriesReader(), new SeriesValidator());
var sequential = new SequentialRunner(loader);
var pipeline = new PipelineRunner(loader);
var parallel = new ParallelRunner(loader);

var menu = new MainMenu(
    settings,
    new DatasetGenerator(),
    sequential,
    pipeline,
    parallel,
    new BenchmarkRunner(sequential, pipeline, parallel),
    new ResultExporter());

await menu.RunAsync();
SafeConsole.WriteLine("Arrivederci.");
