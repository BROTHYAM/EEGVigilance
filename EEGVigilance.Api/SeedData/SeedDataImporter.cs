using System.Text.Json;
using EEGVigilance.Shared.SeedData;
using EEGVigilance.Shared.SeedData.Entities;
using MongoDB.Bson;
using MongoDB.Driver;

namespace EEGVigilance.Api.SeedData;

public static class SeedDataImporter
{
    private const int ExpectedRecordingCount = 23;
    private const int ExpectedChannelCount = 17;
    private const int ExpectedWindowCount = 885;
    private const long ExpectedTotalSeriesValues = 1_750_530;
    private const int BatchSize = 200;
    private const string ExpectedDataset = "SEED-VIG";
    private const string ExpectedFeatureType = "psd_movingAve";
    private static readonly string[] ExpectedBandNames = ["Delta", "Theta", "Alpha", "Beta", "Gamma"];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static async Task<int> RunCommandAsync(
        string[] args,
        IConfiguration configuration,
        string contentRootPath)
    {
        if (!TryParseArguments(args, contentRootPath, out var mode, out var dataDirectory, out var error))
        {
            Console.Error.WriteLine(error);
            return 2;
        }

        try
        {
            var report = await ValidateAsync(dataDirectory);
            Console.WriteLine(
                $"Validación correcta: {report.Recordings.Count} registros, " +
                $"{report.Perclos.Count} series PERCLOS, {report.EegFeatureCount} series EEG, " +
                $"{report.TotalSeriesValues:N0} valores de series.");
            Console.WriteLine("Medias PERCLOS redondeadas (mín./mediana/máx.): 0.268 / 0.448 / 0.736.");

            if (mode == SeedCommand.Validate)
            {
                return 0;
            }

            var connectionString = configuration["MongoSettings:ConnectionString"];
            var databaseName = configuration["MongoSettings:Database"];
            if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(databaseName))
            {
                throw new InvalidOperationException(
                    "MongoSettings:ConnectionString and MongoSettings:Database must be configured for MongoDB commands.");
            }

            var database = new MongoClient(connectionString).GetDatabase(databaseName);
            Console.WriteLine($"Base de datos de destino: {databaseName}");

            if (mode == SeedCommand.Import)
            {
                await EnsureExistingDataIsCompatibleAsync(database, report);
                await EnsureIndexesAsync(database);
                await ImportAsync(database, dataDirectory);
            }

            await VerifyAsync(database, dataDirectory, report);
            Console.WriteLine("Verificación en MongoDB correcta: claves, metadatos y valores de todas las series coinciden con los JSON.");
            return 0;
        }
        catch (InvalidDataException exception)
        {
            Console.Error.WriteLine($"Error de datos: {exception.Message}");
            return 1;
        }
        catch (JsonException exception)
        {
            Console.Error.WriteLine($"Error JSON: {exception.Message}");
            return 1;
        }
        catch (IOException exception)
        {
            Console.Error.WriteLine($"Error de archivo: {exception.Message}");
            return 1;
        }
        catch (UnauthorizedAccessException exception)
        {
            Console.Error.WriteLine($"Acceso denegado: {exception.Message}");
            return 1;
        }
        catch (MongoException exception)
        {
            Console.Error.WriteLine(
                $"Error MongoDB ({exception.GetType().Name}). Revise conexión, permisos e índices; se omiten detalles del servidor para proteger la configuración.");
            return 1;
        }
        catch (TimeoutException)
        {
            Console.Error.WriteLine("Tiempo de espera agotado al comunicarse con MongoDB.");
            return 1;
        }
        catch (InvalidOperationException exception)
        {
            Console.Error.WriteLine($"Error de configuración: {exception.Message}");
            return 1;
        }
    }

    private static bool TryParseArguments(
        string[] args,
        string contentRootPath,
        out SeedCommand mode,
        out string dataDirectory,
        out string error)
    {
        mode = default;
        dataDirectory = Path.Combine(contentRootPath, "SeedData");
        error = string.Empty;
        var commandFound = false;
        var directoryFound = false;

        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--seed-validate":
                    if (commandFound)
                    {
                        error = "Indique solo uno de --seed-validate, --seed-import o --seed-verify.";
                        return false;
                    }

                    mode = SeedCommand.Validate;
                    commandFound = true;
                    break;
                case "--seed-import":
                    if (commandFound)
                    {
                        error = "Indique solo uno de --seed-validate, --seed-import o --seed-verify.";
                        return false;
                    }

                    mode = SeedCommand.Import;
                    commandFound = true;
                    break;
                case "--seed-verify":
                    if (commandFound)
                    {
                        error = "Indique solo uno de --seed-validate, --seed-import o --seed-verify.";
                        return false;
                    }

                    mode = SeedCommand.Verify;
                    commandFound = true;
                    break;
                case "--seed-dir":
                    if (directoryFound || index + 1 >= args.Length || string.IsNullOrWhiteSpace(args[index + 1]))
                    {
                        error = "--seed-dir debe aparecer una sola vez y seguido de una ruta.";
                        return false;
                    }

                    dataDirectory = Path.GetFullPath(args[++index]);
                    directoryFound = true;
                    break;
                default:
                    error = $"Argumento no reconocido: {args[index]}";
                    return false;
            }
        }

        if (!commandFound)
        {
            error = "Indique --seed-validate, --seed-import o --seed-verify.";
            return false;
        }

        return true;
    }

    private static async Task<ValidationReport> ValidateAsync(string dataDirectory)
    {
        var paths = new SeedFilePaths(dataDirectory);
        foreach (var path in paths.All)
        {
            if (!File.Exists(path))
            {
                throw InvalidFile(path, "archivo obligatorio ausente");
            }
        }

        var metadataList = await ReadSmallArrayAsync<DatasetMetadataDto>(paths.Metadata);
        if (metadataList.Count != 1)
        {
            throw InvalidFile(paths.Metadata, $"se esperaba exactamente 1 objeto y se encontraron {metadataList.Count}");
        }

        var metadata = metadataList[0];
        if (metadata is null)
        {
            throw InvalidFile(paths.Metadata, "el objeto de metadatos es null");
        }

        ValidateMetadata(metadata, paths.Metadata);

        var recordings = await ReadSmallArrayAsync<RecordingDto>(paths.Recordings);
        if (recordings.Count != ExpectedRecordingCount)
        {
            throw InvalidFile(paths.Recordings, $"se esperaban {ExpectedRecordingCount} objetos y se encontraron {recordings.Count}");
        }

        var recordingsById = new Dictionary<string, RecordingDto>(StringComparer.Ordinal);
        foreach (var recording in recordings)
        {
            if (recording is null)
            {
                throw InvalidFile(paths.Recordings, "se encontró un elemento null");
            }

            var key = string.IsNullOrWhiteSpace(recording.RecordingId) ? "recordingId vacío" : recording.RecordingId;
            if (string.IsNullOrWhiteSpace(recording.RecordingId))
            {
                throw InvalidFile(paths.Recordings, $"clave {key}: recordingId vacío");
            }

            if (!recordingsById.TryAdd(recording.RecordingId, recording))
            {
                throw InvalidFile(paths.Recordings, $"clave {key}: recordingId duplicado");
            }

            if (string.IsNullOrWhiteSpace(recording.OriginalFileName) ||
                !string.Equals(recording.Dataset, metadata.Dataset, StringComparison.Ordinal))
            {
                throw InvalidFile(paths.Recordings, $"clave {key}: identificador, nombre de archivo o dataset inválido");
            }

            if (recording.ChannelCount != metadata.ChannelCount ||
                recording.BandCount != metadata.Bands.Count ||
                recording.WindowCount != metadata.WindowCount)
            {
                throw InvalidFile(paths.Recordings, $"clave {key}: cantidades incompatibles con dataset_metadata.json");
            }

            if (!double.IsFinite(recording.MeanPerclos) || recording.MeanPerclos is < 0 or > 1)
            {
                throw InvalidFile(paths.Recordings, $"clave {key}: meanPerclos debe ser finito y estar entre 0 y 1");
            }
        }

        var perclos = await ReadSmallArrayAsync<PerclosDto>(paths.Perclos);
        if (perclos.Count != ExpectedRecordingCount)
        {
            throw InvalidFile(paths.Perclos, $"se esperaban {ExpectedRecordingCount} objetos y se encontraron {perclos.Count}");
        }

        var perclosIds = new HashSet<string>(StringComparer.Ordinal);
        long perclosValueCount = 0;
        foreach (var series in perclos)
        {
            if (series is null)
            {
                throw InvalidFile(paths.Perclos, "se encontró un elemento null");
            }

            var key = string.IsNullOrWhiteSpace(series.RecordingId) ? "recordingId vacío" : series.RecordingId;
            if (string.IsNullOrWhiteSpace(series.RecordingId))
            {
                throw InvalidFile(paths.Perclos, $"clave {key}: recordingId vacío");
            }

            if (!perclosIds.Add(series.RecordingId))
            {
                throw InvalidFile(paths.Perclos, $"clave {key}: recordingId duplicado");
            }

            if (!recordingsById.TryGetValue(series.RecordingId, out var recording))
            {
                throw InvalidFile(paths.Perclos, $"clave {key}: no existe el registro relacionado");
            }

            if (series.Values is null || series.Values.Length != metadata.WindowCount)
            {
                throw InvalidFile(paths.Perclos, $"clave {key}: se esperaban {metadata.WindowCount} valores");
            }

            var sum = 0d;
            for (var index = 0; index < series.Values.Length; index++)
            {
                var value = series.Values[index];
                if (!double.IsFinite(value) || value is < 0 or > 1)
                {
                    throw InvalidFile(paths.Perclos, $"clave {key}, índice {index}: PERCLOS debe ser finito y estar entre 0 y 1");
                }

                sum += value;
            }

            var mean = sum / series.Values.Length;
            if (Math.Abs(mean - recording.MeanPerclos) > 1e-12)
            {
                throw InvalidFile(paths.Perclos, $"clave {key}: la media {mean:R} no coincide con meanPerclos {recording.MeanPerclos:R}");
            }

            perclosValueCount += series.Values.Length;
        }

        if (perclosIds.Count != recordingsById.Count)
        {
            throw InvalidFile(paths.Perclos, "falta una serie para uno o más registros");
        }

        if (metadata.Bands.Any(band => band is null))
        {
            throw InvalidFile(paths.Metadata, "se encontró una banda null");
        }

        var bandNames = metadata.Bands.Select(band => band.Name).ToHashSet(StringComparer.Ordinal);
        var eegKeys = new HashSet<string>(StringComparer.Ordinal);
        var eegCountsByRecording = recordingsById.Keys.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        long eegValueCount = 0;
        var eegFeatureCount = 0;

        await using (var stream = File.OpenRead(paths.EegFeatures))
        {
            try
            {
                await foreach (var feature in JsonSerializer.DeserializeAsyncEnumerable<EegFeatureDto>(stream, JsonOptions))
                {
                    if (feature is null)
                    {
                        throw InvalidFile(paths.EegFeatures, "se encontró un elemento null");
                    }

                    if (string.IsNullOrWhiteSpace(feature.RecordingId) ||
                        string.IsNullOrWhiteSpace(feature.Band) ||
                        string.IsNullOrWhiteSpace(feature.FeatureType))
                    {
                        throw InvalidFile(paths.EegFeatures, "la clave de serie contiene campos vacíos");
                    }

                    var key = EegKey(feature.RecordingId, feature.Band, feature.ChannelIndex, feature.FeatureType);
                    if (!recordingsById.ContainsKey(feature.RecordingId))
                    {
                        throw InvalidFile(paths.EegFeatures, $"clave {key}: recordingId desconocido");
                    }

                    if (feature.ChannelIndex < 1 || feature.ChannelIndex > metadata.ChannelCount)
                    {
                        throw InvalidFile(paths.EegFeatures, $"clave {key}: channelIndex fuera del rango 1..{metadata.ChannelCount}");
                    }

                    if (!bandNames.Contains(feature.Band))
                    {
                        throw InvalidFile(paths.EegFeatures, $"clave {key}: banda desconocida");
                    }

                    if (!string.Equals(feature.FeatureType, ExpectedFeatureType, StringComparison.Ordinal))
                    {
                        throw InvalidFile(paths.EegFeatures, $"clave {key}: featureType debe ser {ExpectedFeatureType}");
                    }

                    if (!eegKeys.Add(key))
                    {
                        throw InvalidFile(paths.EegFeatures, $"clave {key}: serie duplicada");
                    }

                    if (feature.Values is null || feature.Values.Length != metadata.WindowCount)
                    {
                        throw InvalidFile(paths.EegFeatures, $"clave {key}: se esperaban {metadata.WindowCount} valores");
                    }

                    for (var index = 0; index < feature.Values.Length; index++)
                    {
                        if (!double.IsFinite(feature.Values[index]))
                        {
                            throw InvalidFile(paths.EegFeatures, $"clave {key}, índice {index}: valor no finito");
                        }
                    }

                    eegCountsByRecording[feature.RecordingId]++;
                    eegFeatureCount++;
                    eegValueCount += feature.Values.Length;
                }
            }
            catch (JsonException exception)
            {
                throw InvalidFile(paths.EegFeatures, $"JSON inválido: {exception.Message}", exception);
            }
        }

        var expectedFeaturesPerRecording = metadata.ChannelCount * metadata.Bands.Count;
        foreach (var (recordingId, count) in eegCountsByRecording)
        {
            if (count != expectedFeaturesPerRecording)
            {
                throw InvalidFile(paths.EegFeatures, $"registro {recordingId}: se esperaban {expectedFeaturesPerRecording} combinaciones canal/banda y se encontraron {count}");
            }
        }

        var expectedEegFeatureCount = ExpectedRecordingCount * ExpectedChannelCount * ExpectedBandNames.Length;
        if (eegFeatureCount != expectedEegFeatureCount)
        {
            throw InvalidFile(paths.EegFeatures, $"se esperaban {expectedEegFeatureCount} series y se encontraron {eegFeatureCount}");
        }

        var totalSeriesValues = eegValueCount + perclosValueCount;
        if (totalSeriesValues != ExpectedTotalSeriesValues)
        {
            throw InvalidFile(paths.EegFeatures, $"se esperaban {ExpectedTotalSeriesValues:N0} valores de series y se encontraron {totalSeriesValues:N0}");
        }

        var sortedMeans = recordings.Select(recording => Math.Round(recording.MeanPerclos, 3)).Order().ToArray();
        if (sortedMeans[0] != 0.268 || sortedMeans[sortedMeans.Length / 2] != 0.448 || sortedMeans[^1] != 0.736)
        {
            throw InvalidFile(paths.Recordings, "las medias PERCLOS redondeadas no coinciden con el control mínimo/mediana/máximo esperado");
        }

        return new ValidationReport(metadata, recordings, perclos, eegKeys, eegFeatureCount, totalSeriesValues);
    }

    private static void ValidateMetadata(DatasetMetadataDto metadata, string path)
    {
        if (string.IsNullOrWhiteSpace(metadata.Dataset) ||
            string.IsNullOrWhiteSpace(metadata.Source) ||
            string.IsNullOrWhiteSpace(metadata.FeatureType) ||
            string.IsNullOrWhiteSpace(metadata.Description) ||
            string.IsNullOrWhiteSpace(metadata.WindowOrder))
        {
            throw InvalidFile(path, "faltan valores obligatorios de metadatos");
        }

        if (metadata.Dataset != ExpectedDataset || metadata.FeatureType != ExpectedFeatureType)
        {
            throw InvalidFile(path, $"dataset debe ser {ExpectedDataset} y featureType debe ser {ExpectedFeatureType}");
        }

        if (metadata.RecordingCount != ExpectedRecordingCount ||
            metadata.ChannelCount != ExpectedChannelCount ||
            metadata.WindowCount != ExpectedWindowCount ||
            metadata.ChannelIndexBase != 1 ||
            metadata.WindowIndexBase != 0)
        {
            throw InvalidFile(path, "conteos o índices base no coinciden con el esquema SEED-VIG esperado");
        }

        if (metadata.TemporalAlignmentVerified)
        {
            throw InvalidFile(path, "temporalAlignmentVerified debe permanecer false hasta verificar la alineación");
        }

        if (metadata.Bands is null || metadata.Bands.Count != ExpectedBandNames.Length)
        {
            throw InvalidFile(path, $"se esperaban {ExpectedBandNames.Length} bandas");
        }

        var expectedFrequencies = new (double Min, double Max)[]
        {
            (1, 4), (4, 8), (8, 14), (14, 31), (31, 50)
        };
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < metadata.Bands.Count; index++)
        {
            var band = metadata.Bands[index];
            if (band is null || string.IsNullOrWhiteSpace(band.Name) || !names.Add(band.Name))
            {
                throw InvalidFile(path, $"banda en posición {index}: nombre vacío o duplicado");
            }

            if (band.Name != ExpectedBandNames[index] ||
                !double.IsFinite(band.MinHz) ||
                !double.IsFinite(band.MaxHz) ||
                band.MinHz != expectedFrequencies[index].Min ||
                band.MaxHz != expectedFrequencies[index].Max)
            {
                throw InvalidFile(path, $"banda en posición {index}: nombre, orden o frecuencias inesperados");
            }
        }
    }

    private static async Task<List<T>> ReadSmallArrayAsync<T>(string path)
    {
        await using var stream = File.OpenRead(path);
        try
        {
            var items = await JsonSerializer.DeserializeAsync<List<T>>(stream, JsonOptions);
            return items ?? throw InvalidFile(path, "se esperaba un array JSON, no null");
        }
        catch (JsonException exception)
        {
            throw InvalidFile(path, $"JSON inválido: {exception.Message}", exception);
        }
    }

    private static async Task EnsureExistingDataIsCompatibleAsync(IMongoDatabase database, ValidationReport report)
    {
        await EnsureExistingKeysAsync(
            database.GetCollection<BsonDocument>("dataset_metadata"),
            new BsonDocument("dataset", 1),
            new HashSet<string>([report.Metadata.Dataset], StringComparer.Ordinal),
            document => ReadStringKey(document, "dataset"));

        var recordingIds = report.Recordings.Select(recording => recording.RecordingId).ToHashSet(StringComparer.Ordinal);
        await EnsureExistingKeysAsync(
            database.GetCollection<BsonDocument>("recordings"),
            new BsonDocument("recordingId", 1),
            recordingIds,
            document => ReadStringKey(document, "recordingId"));
        await EnsureExistingKeysAsync(
            database.GetCollection<BsonDocument>("perclos"),
            new BsonDocument("recordingId", 1),
            recordingIds,
            document => ReadStringKey(document, "recordingId"));
        await EnsureExistingKeysAsync(
            database.GetCollection<BsonDocument>("eeg_features"),
            new BsonDocument { { "recordingId", 1 }, { "band", 1 }, { "channelIndex", 1 }, { "featureType", 1 } },
            report.EegKeys,
            document => EegKey(
                ReadStringKey(document, "recordingId"),
                ReadStringKey(document, "band"),
                ReadIntKey(document, "channelIndex"),
                ReadStringKey(document, "featureType")));
    }

    private static async Task EnsureExistingKeysAsync(
        IMongoCollection<BsonDocument> collection,
        BsonDocument projection,
        HashSet<string> expectedKeys,
        Func<BsonDocument, string> keySelector)
    {
        var documents = await collection
            .Find(FilterDefinition<BsonDocument>.Empty)
            .Project<BsonDocument>(projection)
            .ToListAsync();
        var existingKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var document in documents)
        {
            var key = keySelector(document);
            if (!expectedKeys.Contains(key))
            {
                throw new InvalidDataException(
                    $"La colección {collection.CollectionNamespace.CollectionName} contiene una clave ajena a los JSON: {key}. No se modificó ningún documento.");
            }

            if (!existingKeys.Add(key))
            {
                throw new InvalidDataException(
                    $"La colección {collection.CollectionNamespace.CollectionName} ya contiene la clave duplicada {key}. No se modificó ningún documento.");
            }
        }
    }

    private static async Task EnsureIndexesAsync(IMongoDatabase database)
    {
        var specifications = new[]
        {
            new IndexSpecification("dataset_metadata", new BsonDocument("dataset", 1), "dataset_1"),
            new IndexSpecification("recordings", new BsonDocument("recordingId", 1), "recordingId_1"),
            new IndexSpecification("perclos", new BsonDocument("recordingId", 1), "recordingId_1"),
            new IndexSpecification(
                "eeg_features",
                new BsonDocument { { "recordingId", 1 }, { "band", 1 }, { "channelIndex", 1 }, { "featureType", 1 } },
                "recordingId_1_band_1_channelIndex_1_featureType_1")
        };

        foreach (var specification in specifications)
        {
            var collection = database.GetCollection<BsonDocument>(specification.CollectionName);
            var indexes = await collection.Indexes.ListAsync();
            var indexDocuments = await indexes.ToListAsync();
            BsonDocument? compatibleIndex = null;

            foreach (var index in indexDocuments)
            {
                if (index.GetValue("name", BsonNull.Value).AsString == "_id_")
                {
                    continue;
                }

                var keys = index.GetValue("key", BsonNull.Value).AsBsonDocument;
                var isUnique = index.GetValue("unique", BsonBoolean.False).ToBoolean();
                if (!keys.Equals(specification.Keys) || !isUnique || compatibleIndex is not null)
                {
                    throw new InvalidDataException(
                        $"La colección {specification.CollectionName} tiene un índice incompatible. No se realizó la importación.");
                }

                compatibleIndex = index;
            }

            if (compatibleIndex is null)
            {
                var model = new CreateIndexModel<BsonDocument>(
                    new BsonDocumentIndexKeysDefinition<BsonDocument>(specification.Keys),
                    new CreateIndexOptions { Name = specification.Name, Unique = true });
                await collection.Indexes.CreateOneAsync(model);
            }
        }
    }

    private static async Task ImportAsync(IMongoDatabase database, string dataDirectory)
    {
        var paths = new SeedFilePaths(dataDirectory);
        await ImportDocumentsAsync(
            database.GetCollection<BsonDocument>("dataset_metadata"),
            [ToBsonDocument(SeedDataEntityMapper.ToEntity(await ReadSingleMetadataAsync(paths.Metadata)))],
            ["dataset"]);

        var recordings = await ReadSmallArrayAsync<RecordingDto>(paths.Recordings);
        await ImportDocumentsAsync(
            database.GetCollection<BsonDocument>("recordings"),
            recordings.Select(recording => ToBsonDocument(SeedDataEntityMapper.ToEntity(recording))),
            ["recordingId"]);

        var perclos = await ReadSmallArrayAsync<PerclosDto>(paths.Perclos);
        await ImportDocumentsAsync(
            database.GetCollection<BsonDocument>("perclos"),
            perclos.Select(series => ToBsonDocument(SeedDataEntityMapper.ToEntity(series))),
            ["recordingId"]);

        var collection = database.GetCollection<BsonDocument>("eeg_features");
        var batch = new List<BsonDocument>(BatchSize);
        await using var stream = File.OpenRead(paths.EegFeatures);
        await foreach (var feature in JsonSerializer.DeserializeAsyncEnumerable<EegFeatureDto>(stream, JsonOptions))
        {
            if (feature is null)
            {
                throw InvalidFile(paths.EegFeatures, "se encontró un elemento null durante la importación");
            }

            batch.Add(ToBsonDocument(SeedDataEntityMapper.ToEntity(feature)));
            if (batch.Count == BatchSize)
            {
                await ImportBatchAsync(collection, batch, ["recordingId", "band", "channelIndex", "featureType"]);
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await ImportBatchAsync(collection, batch, ["recordingId", "band", "channelIndex", "featureType"]);
        }
    }

    private static async Task<DatasetMetadataDto> ReadSingleMetadataAsync(string path)
    {
        var items = await ReadSmallArrayAsync<DatasetMetadataDto>(path);
        return items[0];
    }

    private static async Task ImportDocumentsAsync(
        IMongoCollection<BsonDocument> collection,
        IEnumerable<BsonDocument> documents,
        string[] keyFields)
    {
        var batch = new List<BsonDocument>(BatchSize);
        foreach (var document in documents)
        {
            batch.Add(document);
            if (batch.Count == BatchSize)
            {
                await ImportBatchAsync(collection, batch, keyFields);
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await ImportBatchAsync(collection, batch, keyFields);
        }
    }

    private static async Task ImportBatchAsync(
        IMongoCollection<BsonDocument> collection,
        IReadOnlyCollection<BsonDocument> documents,
        string[] keyFields)
    {
        var operations = documents.Select(document =>
        {
            var filter = new BsonDocument();
            foreach (var field in keyFields)
            {
                filter.Add(field, document[field]);
            }

            return (WriteModel<BsonDocument>)new UpdateOneModel<BsonDocument>(
                filter,
                new BsonDocumentUpdateDefinition<BsonDocument>(new BsonDocument("$set", document)))
            {
                IsUpsert = true
            };
        }).ToList();

        var result = await collection.BulkWriteAsync(operations, new BulkWriteOptions { IsOrdered = true });
        Console.WriteLine(
            $"{collection.CollectionNamespace.CollectionName}: lote {documents.Count}; " +
            $"upserts={result.Upserts.Count}, encontrados={result.MatchedCount}, modificados={result.ModifiedCount}.");
    }

    private static async Task VerifyAsync(
        IMongoDatabase database,
        string dataDirectory,
        ValidationReport report)
    {
        var paths = new SeedFilePaths(dataDirectory);
        await VerifyCountAsync(database, "dataset_metadata", 1);
        await VerifyCountAsync(database, "recordings", report.Recordings.Count);
        await VerifyCountAsync(database, "perclos", report.Perclos.Count);
        await VerifyCountAsync(database, "eeg_features", report.EegFeatureCount);

        var metadata = await ReadSingleMetadataAsync(paths.Metadata);
        await VerifyExactDocumentAsync(
            database.GetCollection<BsonDocument>("dataset_metadata"),
            new BsonDocument("dataset", metadata.Dataset),
            ToBsonDocument(SeedDataEntityMapper.ToEntity(metadata)),
            "dataset_metadata",
            metadata.Dataset);

        var recordings = await ReadSmallArrayAsync<RecordingDto>(paths.Recordings);
        var recordingCollection = database.GetCollection<BsonDocument>("recordings");
        foreach (var recording in recordings)
        {
            await VerifyExactDocumentAsync(
                recordingCollection,
                new BsonDocument("recordingId", recording.RecordingId),
                ToBsonDocument(SeedDataEntityMapper.ToEntity(recording)),
                "recordings",
                recording.RecordingId);
        }

        var perclos = await ReadSmallArrayAsync<PerclosDto>(paths.Perclos);
        var perclosCollection = database.GetCollection<BsonDocument>("perclos");
        foreach (var series in perclos)
        {
            await VerifyExactDocumentAsync(
                perclosCollection,
                new BsonDocument("recordingId", series.RecordingId),
                ToBsonDocument(SeedDataEntityMapper.ToEntity(series)),
                "perclos",
                series.RecordingId);
        }

        var eegCollection = database.GetCollection<BsonDocument>("eeg_features");
        var batch = new List<EegFeatureDto>(BatchSize);
        await using var stream = File.OpenRead(paths.EegFeatures);
        await foreach (var feature in JsonSerializer.DeserializeAsyncEnumerable<EegFeatureDto>(stream, JsonOptions))
        {
            if (feature is null)
            {
                throw InvalidFile(paths.EegFeatures, "se encontró un elemento null durante la verificación");
            }

            batch.Add(feature);
            if (batch.Count == BatchSize)
            {
                await VerifyEegBatchAsync(eegCollection, batch);
                batch.Clear();
            }
        }

        if (batch.Count > 0)
        {
            await VerifyEegBatchAsync(eegCollection, batch);
        }
    }

    private static async Task VerifyCountAsync(IMongoDatabase database, string collectionName, int expectedCount)
    {
        var actualCount = await database.GetCollection<BsonDocument>(collectionName)
            .CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty);
        if (actualCount != expectedCount)
        {
            throw new InvalidDataException(
                $"Verificación de {collectionName}: se esperaban {expectedCount} documentos y se encontraron {actualCount}.");
        }

        Console.WriteLine($"Verificación {collectionName}: {actualCount} documentos.");
    }

    private static async Task VerifyExactDocumentAsync(
        IMongoCollection<BsonDocument> collection,
        FilterDefinition<BsonDocument> filter,
        BsonDocument expected,
        string collectionName,
        string key)
    {
        var actual = await collection.Find(filter).FirstOrDefaultAsync();
        if (actual is null)
        {
            throw new InvalidDataException($"Verificación {collectionName}, clave {key}: documento ausente.");
        }

        actual.Remove("_id");
        if (!BsonValuesEqual(actual, expected))
        {
            throw new InvalidDataException($"Verificación {collectionName}, clave {key}: los campos o valores no coinciden con el JSON.");
        }
    }

    private static bool BsonValuesEqual(BsonValue actual, BsonValue expected)
    {
        if (actual.IsNumeric && expected.IsNumeric)
        {
            return actual.ToDouble() == expected.ToDouble();
        }

        if (actual.IsBsonDocument && expected.IsBsonDocument)
        {
            var actualDocument = actual.AsBsonDocument;
            var expectedDocument = expected.AsBsonDocument;
            if (actualDocument.ElementCount != expectedDocument.ElementCount)
            {
                return false;
            }

            foreach (var element in expectedDocument)
            {
                if (!actualDocument.TryGetValue(element.Name, out var actualValue) ||
                    !BsonValuesEqual(actualValue, element.Value))
                {
                    return false;
                }
            }

            return true;
        }

        if (actual.IsBsonArray && expected.IsBsonArray)
        {
            var actualArray = actual.AsBsonArray;
            var expectedArray = expected.AsBsonArray;
            return actualArray.Count == expectedArray.Count &&
                actualArray.Zip(expectedArray).All(pair => BsonValuesEqual(pair.First, pair.Second));
        }

        return actual.Equals(expected);
    }

    private static async Task VerifyEegBatchAsync(
        IMongoCollection<BsonDocument> collection,
        IReadOnlyCollection<EegFeatureDto> features)
    {
        var filters = features.Select(feature => Builders<BsonDocument>.Filter.And(
            Builders<BsonDocument>.Filter.Eq("recordingId", feature.RecordingId),
            Builders<BsonDocument>.Filter.Eq("band", feature.Band),
            Builders<BsonDocument>.Filter.Eq("channelIndex", feature.ChannelIndex),
            Builders<BsonDocument>.Filter.Eq("featureType", feature.FeatureType)));
        var documents = await collection.Find(Builders<BsonDocument>.Filter.Or(filters)).ToListAsync();
        var documentsByKey = new Dictionary<string, BsonDocument>(StringComparer.Ordinal);
        foreach (var document in documents)
        {
            var key = EegKey(
                ReadStringKey(document, "recordingId"),
                ReadStringKey(document, "band"),
                ReadIntKey(document, "channelIndex"),
                ReadStringKey(document, "featureType"));
            if (!documentsByKey.TryAdd(key, document))
            {
                throw new InvalidDataException($"Verificación eeg_features, clave {key}: documento duplicado en MongoDB.");
            }
        }

        foreach (var feature in features)
        {
            var key = EegKey(feature.RecordingId, feature.Band, feature.ChannelIndex, feature.FeatureType);
            if (!documentsByKey.TryGetValue(key, out var document))
            {
                throw new InvalidDataException($"Verificación eeg_features, clave {key}: documento ausente.");
            }

            if (!document.TryGetValue("values", out var value) || !value.IsBsonArray)
            {
                throw new InvalidDataException($"Verificación eeg_features, clave {key}: values no es un array.");
            }

            var values = value.AsBsonArray;
            if (values.Count != feature.Values.Length)
            {
                throw new InvalidDataException($"Verificación eeg_features, clave {key}: longitud de serie distinta.");
            }

            for (var index = 0; index < values.Count; index++)
            {
                if (!values[index].IsNumeric || values[index].ToDouble() != feature.Values[index])
                {
                    throw new InvalidDataException($"Verificación eeg_features, clave {key}, índice {index}: valor distinto al JSON.");
                }
            }
        }
    }

    private static BsonDocument ToBsonDocument(DatasetMetadataEntity metadata) => new()
    {
        { "dataset", metadata.Dataset },
        { "source", metadata.Source },
        { "featureType", metadata.FeatureType },
        { "description", metadata.Description },
        { "recordingCount", metadata.RecordingCount },
        { "channelCount", metadata.ChannelCount },
        { "channelIndexBase", metadata.ChannelIndexBase },
        { "windowCount", metadata.WindowCount },
        { "windowIndexBase", metadata.WindowIndexBase },
        { "windowOrder", metadata.WindowOrder },
        { "temporalAlignmentVerified", metadata.TemporalAlignmentVerified },
        { "bands", new BsonArray(metadata.Bands.Select(band => new BsonDocument
            {
                { "name", band.Name },
                { "minHz", new BsonDouble(band.MinHz) },
                { "maxHz", new BsonDouble(band.MaxHz) }
            })) }
    };

    private static BsonDocument ToBsonDocument(RecordingEntity recording) => new()
    {
        { "recordingId", recording.RecordingId },
        { "originalFileName", recording.OriginalFileName },
        { "dataset", recording.Dataset },
        { "channelCount", recording.ChannelCount },
        { "bandCount", recording.BandCount },
        { "windowCount", recording.WindowCount },
        { "meanPerclos", new BsonDouble(recording.MeanPerclos) }
    };

    private static BsonDocument ToBsonDocument(PerclosEntity series) => new()
    {
        { "recordingId", series.RecordingId },
        { "values", ToBsonArray(series.Values) }
    };

    private static BsonDocument ToBsonDocument(EegFeatureEntity feature) => new()
    {
        { "recordingId", feature.RecordingId },
        { "channelIndex", feature.ChannelIndex },
        { "band", feature.Band },
        { "featureType", feature.FeatureType },
        { "values", ToBsonArray(feature.Values) }
    };

    private static BsonArray ToBsonArray(IEnumerable<double> values) =>
        new(values.Select(value => (BsonValue)new BsonDouble(value)));

    private static string ReadStringKey(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || !value.IsString)
        {
            throw new InvalidDataException($"Un documento existente no tiene una clave {field} de tipo string.");
        }

        return value.AsString;
    }

    private static int ReadIntKey(BsonDocument document, string field)
    {
        if (!document.TryGetValue(field, out var value) || !value.IsNumeric)
        {
            throw new InvalidDataException($"Un documento existente no tiene una clave {field} numérica.");
        }

        return value.ToInt32();
    }

    private static string EegKey(string recordingId, string band, int channelIndex, string featureType) =>
        $"{recordingId}\u001f{band}\u001f{channelIndex}\u001f{featureType}";

    private static InvalidDataException InvalidFile(string path, string message, Exception? inner = null) =>
        new($"{Path.GetFileName(path)}: {message}", inner);

    private enum SeedCommand
    {
        Validate,
        Import,
        Verify
    }

    private sealed record ValidationReport(
        DatasetMetadataDto Metadata,
        List<RecordingDto> Recordings,
        List<PerclosDto> Perclos,
        HashSet<string> EegKeys,
        int EegFeatureCount,
        long TotalSeriesValues);

    private sealed record SeedFilePaths(string Directory)
    {
        public string Metadata => Path.Combine(Directory, "dataset_metadata.json");
        public string Recordings => Path.Combine(Directory, "recordings.json");
        public string Perclos => Path.Combine(Directory, "perclos.json");
        public string EegFeatures => Path.Combine(Directory, "eeg_features.json");
        public string[] All => [Metadata, Recordings, Perclos, EegFeatures];
    }

    private sealed record IndexSpecification(string CollectionName, BsonDocument Keys, string Name);
}
