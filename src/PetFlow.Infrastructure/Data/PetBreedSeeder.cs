using Microsoft.EntityFrameworkCore;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;

namespace PetFlow.Infrastructure.Data
{
    public static class PetBreedSeeder
    {
        public static async Task SeedAsync(PetFlowDbContext context)
        {
            if (await context.PetBreeds.AnyAsync())
                return;

            var breeds = new List<PetBreed>
            {
                // === CÃES (SRD + Raças Populares no Brasil) ===
                new() { Name = "SRD (Sem Raça Definida / Vira-Lata)", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Shih Tzu", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Yorkshire Terrier", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Poodle Toy", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Curly },
                new() { Name = "Poodle Médio", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Curly },
                new() { Name = "Poodle Gigante", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Curly },
                new() { Name = "Lhasa Apso", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Maltês", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Spitz Alemão (Lulu da Pomerânia)", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Bulldog Francês", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Bulldog Inglês", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Pug", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Dachshund (Salsicha / Teckel)", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Pinscher Miniatura", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Chihuahua", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Schnauzer Miniatura", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Bichon Frisé", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Curly },
                new() { Name = "Cavalier King Charles Spaniel", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Jack Russell Terrier", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Fox Paulistinha (Terrier Brasileiro)", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "West Highland White Terrier", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Pequinês", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Boston Terrier", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Papillon", Species = PetSpecies.Dog, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Cocker Spaniel Inglês", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Cocker Spaniel Americano", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Beagle", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Border Collie", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Australian Shepherd (Pastor Australiano)", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Australian Cattle Dog (Blue Heeler)", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Welsh Corgi Pembroke", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Shiba Inu", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Chow Chow", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Shar Pei", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Basset Hound", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Bull Terrier", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Staffordshire Bull Terrier", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "American Pit Bull Terrier", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "American Bully", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Whippet", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Shetland Sheepdog (Sheltie)", Species = PetSpecies.Dog, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Samoieda", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Golden Retriever", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Labrador Retriever", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Pastor Alemão", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Pastor Belga Malinois", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Pastor Branco Suíço", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Husky Siberiano", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Malamute do Alasca", Species = PetSpecies.Dog, DefaultSize = PetSize.GG, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Akita Inu", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Rottweiler", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Dobermann", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Boxer", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Dálmata", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Weimaraner", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Setter Irlandês", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Collie Pelo Longo", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Old English Sheepdog (Bobtail)", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Boiadeiro Bernês (Bernese)", Species = PetSpecies.Dog, DefaultSize = PetSize.GG, DefaultCoatType = PetCoatType.Double },
                new() { Name = "São Bernardo", Species = PetSpecies.Dog, DefaultSize = PetSize.GG, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Dogue Alemão", Species = PetSpecies.Dog, DefaultSize = PetSize.GG, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Cane Corso", Species = PetSpecies.Dog, DefaultSize = PetSize.GG, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Fila Brasileiro", Species = PetSpecies.Dog, DefaultSize = PetSize.GG, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Mastiff Inglês", Species = PetSpecies.Dog, DefaultSize = PetSize.GG, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Terra Nova (Newfoundland)", Species = PetSpecies.Dog, DefaultSize = PetSize.GG, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Dogo Argentino", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Rhodesian Ridgeback", Species = PetSpecies.Dog, DefaultSize = PetSize.G, DefaultCoatType = PetCoatType.Short },

                // === GATOS (SRD + Raças Populares no Brasil) ===
                new() { Name = "SRD (Gato Sem Raça Definida)", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Siamês", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Persa", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Maine Coon", Species = PetSpecies.Cat, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Ragdoll", Species = PetSpecies.Cat, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Angorá Turco", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "British Shorthair", Species = PetSpecies.Cat, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Bengal", Species = PetSpecies.Cat, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Sphynx", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Himalaio", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Scottish Fold", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Exótico Pelo Curto", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Azul Russo", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Abissínio", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Sagrado da Birmânia", Species = PetSpecies.Cat, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Long },
                new() { Name = "Norueguês da Floresta", Species = PetSpecies.Cat, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Siberiano", Species = PetSpecies.Cat, DefaultSize = PetSize.M, DefaultCoatType = PetCoatType.Double },
                new() { Name = "Munchkin", Species = PetSpecies.Cat, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },

                // === OUTROS ===
                new() { Name = "Coelho", Species = PetSpecies.Other, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Porquinho-da-Índia", Species = PetSpecies.Other, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short },
                new() { Name = "Ave / Calopsita", Species = PetSpecies.Other, DefaultSize = PetSize.P, DefaultCoatType = PetCoatType.Short }
            };

            context.PetBreeds.AddRange(breeds);
            await context.SaveChangesAsync();
        }
    }
}

