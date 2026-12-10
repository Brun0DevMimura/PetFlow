using System.Globalization;
using System.Text;
using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Blazor.Services
{
    public interface IPatientImportService
    {
        string GenerateTemplate();
        List<CreatePatientDto> ParseCsv(string csvContent);
        Task<ImportPatientsResult> ImportPatientsAsync(List<CreatePatientDto> patients);
    }

    public class PatientImportService : IPatientImportService
    {
        private readonly IPatientService _patientService;

        public PatientImportService(IPatientService patientService)
        {
            _patientService = patientService;
        }

        public string GenerateTemplate()
        {
            var sb = new StringBuilder();
            
            // Header
            sb.AppendLine("Nome Completo*,Email,Telefone Celular*,Telefone Emergência,Nome Contato Emergência,Telefone Fixo,CPF,RG,Data de Nascimento,Gênero,Tipo Sanguíneo,CEP,Logradouro,Número,Complemento,Bairro,Cidade,Estado,País,Histórico Clínico,CID-10,Apelido");
            
            // Example row
            sb.AppendLine("João da Silva,joao@email.com,(11) 98765-4321,(11) 91234-5678,Maria da Silva,(11) 3333-4444,123.456.789-00,12.345.678-9,15/03/1985,Masculino,O+,01234-567,Rua Exemplo,123,Apto 11,Centro,São Paulo,SP,Brasil,Dor lombar crônica,M54.5,Jão");
            
            return sb.ToString();
        }

        public List<CreatePatientDto> ParseCsv(string csvContent)
        {
            var patients = new List<CreatePatientDto>();
            
            // Use a more robust way to split records that respects quotes and potential newlines within them
            var records = ParseCsvRecords(csvContent);

            if (records.Count < 2) return patients;

            // Detect separator from header (already handled by ParseCsvRecords but kept for format detection if needed)
            var header = records[0];
            bool isNewFormat = header.Count > 16;

            for (int i = 1; i < records.Count; i++)
            {
                var values = records[i];

                if (values.Count < 3) continue; // Basic requirement (Name, Email, Phone)

                CreatePatientDto patient;

                if (isNewFormat)
                {
                    // Handle CID-10 - Index 20
                    string? cid10Json = null;
                    if (values.Count > 20 && !string.IsNullOrWhiteSpace(values[20]))
                    {
                        var codes = values[20].Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                        var cidList = codes.Select(c => 
                        {
                            var cleaned = c.Trim().Replace("\"", "\\\"");
                            return $"{{\"code\":\"{cleaned.ToUpper()}\",\"description\":\"{cleaned.ToUpper()}\"}}";
                        });
                        cid10Json = $"[{string.Join(",", cidList)}]";
                    }

                    patient = new CreatePatientDto
                    {
                        FullName = values.Count > 0 ? values[0].Trim() : "",
                        Email = values.Count > 1 && !string.IsNullOrWhiteSpace(values[1]) ? values[1].Trim() : null,
                        Phone = values.Count > 2 ? values[2].Trim() : "",
                        EmergencyPhone = values.Count > 3 && !string.IsNullOrWhiteSpace(values[3]) ? values[3].Trim() : null,
                        EmergencyContactName = values.Count > 4 && !string.IsNullOrWhiteSpace(values[4]) ? values[4].Trim() : null,
                        LandlinePhone = values.Count > 5 && !string.IsNullOrWhiteSpace(values[5]) ? values[5].Trim() : null,
                        CPF = values.Count > 6 && !string.IsNullOrWhiteSpace(values[6]) ? values[6].Trim() : null,
                        RG = values.Count > 7 && !string.IsNullOrWhiteSpace(values[7]) ? values[7].Trim() : null,
                        BirthDate = values.Count > 8 && !string.IsNullOrWhiteSpace(values[8]) ? ParseDate(values[8]) : null,
                        Gender = values.Count > 9 && !string.IsNullOrWhiteSpace(values[9]) ? values[9].Trim() : null,
                        BloodType = values.Count > 10 && !string.IsNullOrWhiteSpace(values[10]) ? values[10].Trim() : null,
                        ZipCode = values.Count > 11 && !string.IsNullOrWhiteSpace(values[11]) ? values[11].Trim() : null,
                        Address = values.Count > 12 && !string.IsNullOrWhiteSpace(values[12]) ? values[12].Trim() : null,
                        Number = values.Count > 13 && !string.IsNullOrWhiteSpace(values[13]) ? values[13].Trim() : null,
                        Complement = values.Count > 14 && !string.IsNullOrWhiteSpace(values[14]) ? values[14].Trim() : null,
                        Neighborhood = values.Count > 15 && !string.IsNullOrWhiteSpace(values[15]) ? values[15].Trim() : null,
                        City = values.Count > 16 && !string.IsNullOrWhiteSpace(values[16]) ? values[16].Trim() : null,
                        State = values.Count > 17 && !string.IsNullOrWhiteSpace(values[17]) ? values[17].Trim() : null,
                        Country = values.Count > 18 && !string.IsNullOrWhiteSpace(values[18]) ? values[18].Trim() : null,
                        ClinicalHistory = values.Count > 19 && !string.IsNullOrWhiteSpace(values[19]) ? values[19].Trim() : null,
                        Cid10Codes = cid10Json,
                        Nickname = values.Count > 21 && !string.IsNullOrWhiteSpace(values[21]) ? values[21].Trim() : null
                    };
                }
                else
                {
                    // Handle CID-10 (Old Format) - Index 13
                    string? cid10Json = null;
                    if (values.Count > 13 && !string.IsNullOrWhiteSpace(values[13]))
                    {
                        var codes = values[13].Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                        var cidList = codes.Select(c => 
                        {
                            var cleaned = c.Trim().Replace("\"", "\\\"");
                            return $"{{\"code\":\"{cleaned.ToUpper()}\",\"description\":\"{cleaned.ToUpper()}\"}}";
                        });
                        cid10Json = $"[{string.Join(",", cidList)}]";
                    }

                    patient = new CreatePatientDto
                    {
                        FullName = values.Count > 0 ? values[0].Trim() : "",
                        Email = values.Count > 1 && !string.IsNullOrWhiteSpace(values[1]) ? values[1].Trim() : null,
                        Phone = values.Count > 2 ? values[2].Trim() : "",
                        CPF = values.Count > 3 && !string.IsNullOrWhiteSpace(values[3]) ? values[3].Trim() : null,
                        BirthDate = values.Count > 4 && !string.IsNullOrWhiteSpace(values[4]) ? ParseDate(values[4]) : null,
                        ZipCode = values.Count > 5 && !string.IsNullOrWhiteSpace(values[5]) ? values[5].Trim() : null,
                        Address = values.Count > 6 && !string.IsNullOrWhiteSpace(values[6]) ? values[6].Trim() : null,
                        Number = values.Count > 7 && !string.IsNullOrWhiteSpace(values[7]) ? values[7].Trim() : null,
                        Complement = values.Count > 8 && !string.IsNullOrWhiteSpace(values[8]) ? values[8].Trim() : null,
                        Neighborhood = values.Count > 9 && !string.IsNullOrWhiteSpace(values[9]) ? values[9].Trim() : null,
                        City = values.Count > 10 && !string.IsNullOrWhiteSpace(values[10]) ? values[10].Trim() : null,
                        State = values.Count > 11 && !string.IsNullOrWhiteSpace(values[11]) ? values[11].Trim() : null,
                        ClinicalHistory = values.Count > 12 && !string.IsNullOrWhiteSpace(values[12]) ? values[12].Trim() : null,
                        Cid10Codes = cid10Json
                    };
                }

                patients.Add(patient);
            }

            return patients;
        }

        private List<List<string>> ParseCsvRecords(string csvContent)
        {
            var records = new List<List<string>>();
            if (string.IsNullOrWhiteSpace(csvContent)) return records;

            // Detect separator from first line
            char separator = ',';
            var firstLineEnd = csvContent.IndexOfAny(new[] { '\r', '\n' });
            if (firstLineEnd > 0)
            {
                var firstLine = csvContent.Substring(0, firstLineEnd);
                if (firstLine.Contains(';')) separator = ';';
            }

            var currentRecord = new List<string>();
            var currentValue = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < csvContent.Length; i++)
            {
                char c = csvContent[i];

                if (c == '"')
                {
                    if (inQuotes && i + 1 < csvContent.Length && csvContent[i + 1] == '"')
                    {
                        currentValue.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == separator && !inQuotes)
                {
                    currentRecord.Add(currentValue.ToString());
                    currentValue.Clear();
                }
                else if ((c == '\r' || c == '\n') && !inQuotes)
                {
                    // Handle CRLF
                    if (c == '\r' && i + 1 < csvContent.Length && csvContent[i + 1] == '\n')
                    {
                        i++;
                    }

                    if (currentValue.Length > 0 || currentRecord.Count > 0)
                    {
                        currentRecord.Add(currentValue.ToString());
                        records.Add(currentRecord);
                        currentRecord = new List<string>();
                        currentValue.Clear();
                    }
                }
                else
                {
                    currentValue.Append(c);
                }
            }

            // Last record
            if (currentValue.Length > 0 || currentRecord.Count > 0)
            {
                currentRecord.Add(currentValue.ToString());
                records.Add(currentRecord);
            }

            return records;
        }

        private string[] ParseCsvLine(string line, char separator)
        {
            var values = new List<string>();
            var currentValue = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    // Handle escaped quotes ""
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        currentValue.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == separator && !inQuotes)
                {
                    values.Add(currentValue.ToString());
                    currentValue.Clear();
                }
                else
                {
                    currentValue.Append(c);
                }
            }

            values.Add(currentValue.ToString());
            return values.ToArray();
        }

        private DateTime? ParseDate(string dateStr)
        {
            dateStr = dateStr.Trim();
            
            // Try ISO format first (YYYY-MM-DD)
            if (DateTime.TryParseExact(dateStr, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date1))
                return date1;

            // Try Brazilian format (DD/MM/YYYY)
            if (DateTime.TryParseExact(dateStr, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date2))
                return date2;

            // Try general parse
            if (DateTime.TryParse(dateStr, out var date3))
                return date3;

            return null;
        }

        public async Task<ImportPatientsResult> ImportPatientsAsync(List<CreatePatientDto> patients)
        {
            return await _patientService.ImportPatientsAsync(patients);
        }
    }
}
