using Microsoft.EntityFrameworkCore;
using Microsoft.ML;
using Microsoft.ML.Trainers;
using Biblioteca.Data;
using Biblioteca.Models;

namespace Biblioteca.Services
{
    public class RecommenderTrainer(LibraryContext db, IWebHostEnvironment env)
    {
        public async Task<(double Rmse, int Count)> TrainAsync()
        {
            // 1. Citim evaluările din baza de date și le mapăm la BookRating
            var ratings = await db.Rating.AsNoTracking()
                .Select(r => new BookRating
                {
                    UserId = r.ReaderId,
                    BookId = r.BookID,
                    Rating = r.Stars
                })
                .ToListAsync();

            var ml = new MLContext(seed: 1);
            var data = ml.Data.LoadFromEnumerable(ratings);
            var split = ml.Data.TrainTestSplit(data, testFraction: 0.2);

            // 2. Același pipeline de antrenare ca în Î4 (Matrix Factorization)
            var options = new MatrixFactorizationTrainer.Options
            {
                MatrixColumnIndexColumnName = "UserIdEncoded",
                MatrixRowIndexColumnName = "BookIdEncoded",
                LabelColumnName = "Label",
                NumberOfIterations = 20,
                ApproximationRank = 100
            };

            var pipeline = ml.Transforms.Conversion.MapValueToKey(
                    outputColumnName: "UserIdEncoded",
                    inputColumnName: nameof(BookRating.UserId))
                .Append(ml.Transforms.Conversion.MapValueToKey(
                    outputColumnName: "BookIdEncoded",
                    inputColumnName: nameof(BookRating.BookId)))
                .Append(ml.Recommendation().Trainers.MatrixFactorization(options));

            var model = pipeline.Fit(split.TrainSet);

            // 3. Evaluăm pe setul de test și salvăm modelul în MLModels/BookRecommender.zip
            var predictions = model.Transform(split.TestSet);
            var metrics = ml.Regression.Evaluate(predictions, labelColumnName: "Label");

            var modelDir = Path.Combine(env.ContentRootPath, "MLModels");
            Directory.CreateDirectory(modelDir);
            var modelPath = Path.Combine(modelDir, "BookRecommender.zip");

            ml.Model.Save(model, data.Schema, modelPath);

            return (metrics.RootMeanSquaredError, ratings.Count);
        }
    }
}