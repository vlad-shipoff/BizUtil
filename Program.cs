using BizUtil;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlTypes;
using System;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading;
using static System.Net.WebRequestMethods;


namespace BizUtil
{
    internal class Program
    {
        static string bcsConnectionString;
        static string dmConnectionString;
        public static string ftpServer;
        static string ftpPort;
        static string dmWorkFolder;
        static string bcsQuery;
        static string dmQuery;
        public static string orderNumber;
        static string gtin;
        public static string brain2Ip;
        public static string brain2Port;
        public static string connectServiceIp;
        static string glpName;
        static string license;
        static bool autoClear;
        static string plu;
        static string prodDate;

        static async Task Main(string[] args)
        {
            //string result = "";
            //var result;
            List<string> codes;
            List<PackageCaptureData> weights = new List<PackageCaptureData>();

            if (args.Length == 0)
            {
                Console.WriteLine("Bizutil -put | -get\n-put - запись кодов в этикетировщик\n-get - получить .json с данными веса");
                return;
            }
            try
            {
                //ToLog("Старт программы");
                //ToLog("GetConfiguration");
                GetConfiguration();
                ToLog("*** Старт программы *** GetOrderNumber");
                GetOrderNumber();

                if (args[0] == "-put")  // отправка кодов
                {
                    //ToLog("GetCodes");
                    //codes = GetCodes();

                    //if (codes != null)
                    //{
                        //if (codes.Count > 0)
                       // {
                        //   ToLog("GenerateFileContent");
                        //   string fileContext = GenerateFileContent(codes);
                        string fileContext = dmWorkFolder + "\\bizerba_files\\" + orderNumber + ".txt";  //GenerateFileContent(codes);

                        if (autoClear) await ClearBuffer();  // _connect.BRAIN Professional ?

                            //ToLog("UploadFile");
                            UploadFile(fileContext);
                    //CodesOn();
                     //   }
                   // }
                }
                else        // генерация .json
                {
                    ToLog($"Лицензия: {license}");
                    if (license == "Capture")  // 
                    {
                        //----------------------------------------------------------                        //string fileName = "CaptureData2.json";
                        //using (FileStream fileStream = System.IO.File.OpenRead(fileName))
                        //{
                        //    Encoding encoding = Encoding.UTF8;
                        //    using (StreamReader streamReader = new StreamReader(fileStream, encoding))
                        //    result = streamReader.ReadToEnd();  // Читать поток и конвертировать его в строку
                        //    string wstr = "u001D";
                        //    result = result.Replace("@1D", $"\\{wstr}");
                        //}
                        //----------------------------------------------------------
                        CaptureService captureService = new CaptureService($"http://{Program.brain2Ip}:9997/api/v1/");
                        ToLog($"GetCaptureData {Program.brain2Ip}" );
                        var result = await captureService.GetCaptureData();//.ToString();
                        Thread.Sleep(1000);
                        ToLog($"result.length = {result.ToString().Length}\n {result.ToString()}");
                        //if (result.ToString().Length > 50)
                            weights = captureService.ExtractCaptureData(result.ToString());
                        //else throw new Exception("GetCaptureData: Записей не найдено!");
                    }
                    else            // 2DB
                    {
                        ToLog("GetWeightData");
                        weights = GetWeightData();
                    }
                    //if(weights.Count > 0)
                    //{
                        SaveJson(weights);
                        ToLog($"SaveJson: сохранено записей {weights.Count()}");
                    //}
                    await CodesOff();
                }
            }
            catch (Exception ex)
            {
                ToLog(ex.ToString());
                Console.WriteLine(ex.ToString());
            }
        }
        static void GetConfiguration()
        {
            try
            {
                //bcsConnectionString = ConfigurationManager.ConnectionStrings["Bct2DbConnection"].ConnectionString;
                //dmConnectionString = ConfigurationManager.ConnectionStrings["DmDbConnection"].ConnectionString;
                ftpServer = ConfigurationManager.AppSettings["FtpServer"].ToString();
                ftpPort = ConfigurationManager.AppSettings["FtpPort"].ToString();
                dmQuery = ConfigurationManager.AppSettings["DmQuery"].ToString();
                dmWorkFolder = ConfigurationManager.AppSettings["DmWorkFolder"].ToString();
                bcsQuery = ConfigurationManager.AppSettings["BcsQuery"].ToString();
                //gtin = ConfigurationManager.AppSettings["CurrentGTIN"].ToString().Substring(1, 12);   // 
                brain2Ip = ConfigurationManager.AppSettings["Brain2Ip"].ToString();   // 
                brain2Port = ConfigurationManager.AppSettings["Brain2Port"].ToString();   // Capture IP для получения данных
                connectServiceIp = ConfigurationManager.AppSettings["ConnectServiceIp"].ToString();   // ConnectService/ConnectBrain IP для связи с этикетировщиками
                glpName = ConfigurationManager.AppSettings["GlpName"].ToString();   // 
                autoClear = Boolean.Parse(ConfigurationManager.AppSettings["AutoClear"].ToString());   // _connect.Brain Professional 
                license = ConfigurationManager.AppSettings["License"].ToString();
            }
            catch (Exception ex)
            {
                ToLog(ex.ToString());
                throw new Exception("Ошибка чтения конфигурации!" + ex.ToString());
            }
        }
        static void GetOrderNumber()
        {
            string[] lines;
            string fullPath;

            fullPath = dmWorkFolder + "\\plu.txt";
            try
            {
                // PLU, дата производства
                lines = System.IO.File.ReadAllLines(fullPath);
                if (lines != null)
                {
                    plu = lines[0];
                    if (String.IsNullOrEmpty(plu))
                    {
                        throw new Exception($"Файл {fullPath} не содержит номер PLU!");
                    }
                    string wrk = lines[1];
                    if (String.IsNullOrEmpty(wrk))
                    {
                        throw new Exception($"Файл {fullPath} не содержит дату производства!");
                    }
                    // string dateString = "2024-12-10";
                    if (wrk.Length>10) wrk=wrk.Substring(0,10);
                    string format = "dd.MM.yyyy"; // HH:mm:ss";
                    DateTime result;
                    ToLog("DDD - " + wrk);
                    if (DateTime.TryParseExact(wrk, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
                    {
                        prodDate = result.ToString("ddMMyy");
                        ToLog($"PLU: {plu}, Дата производства: {prodDate}");
                    }
                    else
                    {
                        throw new Exception($"Не удалось преобразовать дату производства! {wrk}");
                    }
                }
            }
            catch (Exception ex)
            {
                ToLog(ex.ToString());
                throw new Exception($"Ошибка чтения {fullPath}\n{ex.ToString()}");
            }
            fullPath = dmWorkFolder + "\\self.txt";
            try 
            { 
                // номер заказа, GTIN
                lines = System.IO.File.ReadAllLines(fullPath);
                if (lines != null)
                {
                    orderNumber = lines[0];
                    if (String.IsNullOrEmpty(orderNumber))
                    {
                        throw new Exception($"Файл {fullPath} не содержит номер заказа!");
                    }
                    gtin = lines[5];
                    if (String.IsNullOrEmpty(gtin))
                    {
                        throw new Exception($"Файл {fullPath} не содержит GTIN!");
                    }
                    if (gtin.Length == 14)
                        gtin = gtin.Substring(0, 13);
                   
                    ToLog($"Заказ: {orderNumber}, GTIN: {gtin}");
                }
            }
            catch (Exception ex)
            {
                ToLog(ex.ToString());
                throw new Exception($"Ошибка чтения {fullPath}\n{ex.ToString()}");
            }
        }
        static List<string> GetCodes()
        {
            List<string> codes = new List<string>();
            SqlConnection sqlCon; // = new SqlConnection(dmConnectionString);
            SqlCommand sqlCmd; // = new SqlCommand(dmQuery + orderNumber);
            int cnt = 0;
            try
            {
                using (sqlCon = new SqlConnection(dmConnectionString))
                {
                    sqlCon.Open();
                    sqlCmd = new SqlCommand(dmQuery, sqlCon);
                    sqlCmd.Parameters.AddWithValue("@ID_ORDER", orderNumber);
                    SqlDataReader rdr = sqlCmd.ExecuteReader();
                    while (rdr.Read())
                    {
                        codes.Add(rdr["kod_KM"].ToString());
                        cnt++;
                    }
                    sqlCon.Close();
                    ToLog($"Прочитано записей: {cnt}");
                }
                return codes;
            }
            catch (Exception ex)
            {
                ToLog(ex.ToString());
                throw new Exception(ex.ToString());
            }
        }
        static string GenerateFileContent(List<string> codes)
        {
            StringBuilder sb = new StringBuilder();
            string s21, s91, s92, s93;
            int pos, i;
            bool longCod;

            if (codes[0].Length > 50)           // длинный криптохвост
            {
                longCod = true;
                sb.AppendLine("GL6E|GT61|GT62|GT63|GT64|");
            }
            else                                // короткий криптохвост    
            {
                longCod = false;
                sb.AppendLine("GL6E|GT61|GT62|GT64|");
            }

            try
            {
                for (i = 0; i < codes.Count; i++)
                {
                    if (longCod)   // длинный криптохвост
                    {
                        s21 = codes[i].Substring(18, 13);
                        s91 = codes[i].Substring(34, 4);
                        pos = codes[i].IndexOf("\u001d92");
                        s92 = codes[i].Substring(pos + 2);

                        sb.AppendLine($"{i + 1}|{s21}|{s91}|{s92}|{orderNumber}|");
                    }
                    else           // короткий криптохвост
                    {
                        s21 = codes[i].Substring(18, 6);
                        //pos = kMs[i].kod_KM.IndexOf("\u001d93");
                        s93 = codes[i].Substring(27);

                        sb.AppendLine($"{i + 1}|{s21}|{s93}|{orderNumber}|");
                    }
                }
                ToLog($"Записано строк: {i}");
            }
            catch (Exception e)
            {
                ToLog(e.ToString());
                throw new Exception(e.ToString());
            }
            return sb.ToString();
        }
        static void UploadFile(string content)
        {
            string username = "bizuser";
            string password = "bizerba";
            string ftpUri = $"ftp://{ftpServer}/uniquePckData/codes.txt";

            ToLog("UploadFile - "+content);


            Ping ping = new Ping();
            try
            {
                PingReply pingreply = ping.Send(ftpServer, 2000);
                if (pingreply.Status != IPStatus.Success)
                {
                    throw new Exception($"Отсутствует ping с устройством {ftpServer}!");
                }
            }
            catch (PingException ex)
            {
                ToLog(ex.ToString());
                throw new Exception(ex.ToString());

            }
            Console.WriteLine("Загрузка кодов маркировки...");
            try
            {
                //string tempFilePath = Path.GetTempFileName();
                //tempFilePath = tempFilePath.Replace(".tmp", ".txt");
                //ToLog($"Tempfile = {tempFilePath}");
                //System.IO.File.WriteAllText(tempFilePath, content, Encoding.ASCII);

                FtpWebRequest request = (FtpWebRequest)WebRequest.Create(ftpUri);
                request.Method = WebRequestMethods.Ftp.UploadFile;
                request.Credentials = new NetworkCredential(username, password);
                request.UseBinary = true;
                // request.UsePassive = true; // Настройте в зависимости от требований FTP-сервера

                //using (Stream fileStream = System.IO.File.OpenRead(tempFilePath))
                using (Stream fileStream = System.IO.File.OpenRead(content))

                using (Stream ftpStream = request.GetRequestStream())
                {
                    fileStream.CopyTo(ftpStream);
                    ToLog($"Файл {content} загружен на {glpName} ({ftpServer})");
                }
            }
            catch (Exception ex)
            {
                ToLog(ex.ToString());
                throw new Exception("Ошибка записи на FTP сервер!\n" + ex.ToString());
            }
        }

        static List<PackageCaptureData> GetWeightData()
        {
            string s31, s21, s91, s92, s93, weight, code;
            List<PackageCaptureData> weightData = new List<PackageCaptureData>();
            SqlConnection sqlCon; // = new SqlConnection(dmConnectionString);
            SqlCommand sqlCmd; // = new SqlCommand(dmQuery + orderNumber);
            int i;
            try
            {
                using (sqlCon = new SqlConnection(bcsConnectionString))
                {
                    sqlCon.Open();
                    sqlCmd = new SqlCommand(bcsQuery, sqlCon);
                    sqlCmd.Parameters.AddWithValue("@GTIN", gtin);
                    SqlDataReader rdr = sqlCmd.ExecuteReader();
                    while (rdr.Read())
                    {
                        s31 = rdr[4].ToString();
                        if (s31.Length == 12)
                            s31 = "0" + s31;
                        i = GetCheckDigit(s31);
                        s31 += i.ToString();
                        weight = rdr[3].ToString().Replace("KG;-3;", "");
                        if (rdr[7].ToString().Length > 10)  // длинный
                        {
                            s21 = rdr[5].ToString().Substring(0, 13);
                            s91 = rdr[6].ToString().Substring(0, 4);
                            s92 = rdr[7].ToString().Substring(0, 44);
                            code = "01" + s31.Substring(0, 14) + "21" + s21 + "\u001d91" + s91 + "\u001D92" + s92;
                        }
                        else                                          // короткий
                        {
                            s21 = rdr[5].ToString().Substring(0, 6).Replace("'", "''");
                            s93 = rdr[6].ToString().Substring(0, 4).Replace("'", "''");
                            code = "01" + s31 + "21" + s21 + "\u001d93" + s93;
                        }
                        //----------------------------------------------------
                        var wd = new PackageCaptureData (int.Parse( weight), code);
                        weightData.Add(wd);
                        //----------------------------------------------------
                    }
                    sqlCon.Close();
                    ToLog($"Прочитано записей: { weightData.Count()}");
                }
                return weightData;
            }
            catch (Exception ex)
            {
                ToLog(ex.ToString());
                throw new Exception(ex.ToString());
            }
        }
        static void SaveJson(List<PackageCaptureData> weights)
        {
            try
            {
                string jsonString = JsonSerializer.Serialize(weights);
                string workFolder = dmWorkFolder.Replace("DIARMARK", "BizerbaCLient"); //  "C:\\DIAR\\BizerbaCLient"; //Directory.GetCurrentDirectory();
                //string docPath = dmWorkDir;

                // Write the specified text asynchronously to a new file named "WriteTextAsync.txt".

                using (StreamWriter outputFile = new StreamWriter(Path.Combine(workFolder, "JSON\\" + orderNumber + ".json")))
                {
                    outputFile.Write(jsonString);
                }
            }
            catch (Exception ex)
            {
                ToLog(ex.ToString());
                throw new Exception(ex.ToString());
            }
        }
        public static void ToLog(string str)
        {
            try
            {
                System.IO.File.AppendAllText($"BizUtil_{glpName}_{DateTime.Now.ToString("yy-MM-dd")}.log", DateTime.Now.ToString("\ndd-MM-yy HH:mm:ss    ") + str);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString() +"\n Str="+str);
            }
            //--------------------------------------------------------
            try
            {
                string directoryPath = ""; //  путь к папке
                int daysOld = 7; // Файлы старше этого срока будут удалены

                // Получаем все файлы в каталоге
                string[] files = Directory.GetFiles(Directory.GetCurrentDirectory(), "BizUtil*.log");

                foreach (string file in files)
                {
                    // Создаём объект FileInfo для получения метаданных файла
                    FileInfo fi = new FileInfo(file);

                    // Проверяем, старше ли дата создания файла заданного срока
                    if (fi.CreationTime < DateTime.Now.AddDays(-daysOld))
                    {
                        //Console.WriteLine($"Файл {file} будет удалён.");
                        System.IO.File.Delete(file); // Удаляем файл
                    }
                }
            }catch (Exception ex) 
            { 
                Console.WriteLine(ex.ToString());
            }
            //--------------------------------------------------------
        }

        public static int GetCheckDigit(string str)
        {
            int sum1 = 0, sum2 = 0, check = -1, pos = 1;

            if (str.Length != 13)
            {
                return (-1);
            }
            for (int i = str.Length - 1; i >= 0; i--, pos++)
            {
                if (pos % 2 == 0)
                {
                    sum2 += (int)Char.GetNumericValue(str[i]);
                }
                else
                {
                    sum1 += (int)Char.GetNumericValue(str[i]);
                }
            }
            int ii = (sum1 * 3 + sum2) % 10;
            if (ii != 0)
                check = 10 - ii;
            else check = 0;

            return (check);
        }
        static async Task ClearBuffer()
        {
            string request;
            HttpClient client = new HttpClient();

            Console.WriteLine("Очистка буфера кодов маркировки...");
           
            // выключить уникальные данные
             await CodesOff();
            /*request = $"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!GW7D|0&timeout=200";
            ToLog("1 - " + request);
            //client.BaseAddress = new Uri($"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!GW7D|0&timeout=200");
            using HttpResponseMessage response = await client.GetAsync(request);
            if (response.IsSuccessStatusCode)              // Проверяем успешность ответа
            {
                string responseBody = await response.Content.ReadAsStringAsync();
                ToLog("ClearBuffer Codes Off: "+responseBody);
            }
            else
            {
                string errString = $"ClearBuffer Codes Off Ошибка: {response.StatusCode} - {response.ReasonPhrase}";
                throw new Exception(errString);
            }
            */
            // очистить уникальные данные
            request = $"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!XX13&timeout=200";
            ToLog("2 - " + request);

            using HttpResponseMessage response2 = await client.GetAsync(request);

            if (response2.IsSuccessStatusCode)
            {
                string response2Body = await response2.Content.ReadAsStringAsync();
                ToLog("Очистка буфера - " + response2Body);
            }
            else
            {
                string errString = $"ClearBuffer Clear Codes Ошибка: {response2.StatusCode} - {response2.ReasonPhrase}";
                throw new Exception(errString);
            }

            // включить уникальные данные
            request = $"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!GW7D|1&timeout=600";
            ToLog("3 - " + request);
            
            using HttpResponseMessage response3 = await client.GetAsync(request);

            if (response3.IsSuccessStatusCode)
            {
                string responseBody = await response3.Content.ReadAsStringAsync();
                ToLog("Включение кодов - " + responseBody);
            }
            else
            {
                string errString = $"ClearBuffer Codes On Ошибка: {response3.StatusCode} - {response3.ReasonPhrase}";
                throw new Exception(errString);
            }
            // установка PLU                                                                        A!XV00|GL19|1|LX02
            request = $"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!XV00|GL19|{plu}|LX02&timeout=600";
            ToLog("4 - " + request);
            
            using HttpResponseMessage response4 = await client.GetAsync(request);

            if (response4.IsSuccessStatusCode)
            {
                string responseBody = await response4.Content.ReadAsStringAsync();
                ToLog("Установка PLU - " + responseBody);
            }
            else
            {
                string errString = $"ClearBuffer set PLU Ошибка: {response4.StatusCode} - {response4.ReasonPhrase}";
                throw new Exception(errString);
            }
            // установка даты производства
            request = $"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!GL06|{prodDate}&timeout=600";
            ToLog("5 - " + request);
            
            using HttpResponseMessage response5 = await client.GetAsync(request);

            if (response5.IsSuccessStatusCode)
            {
                string responseBody = await response5.Content.ReadAsStringAsync();
                ToLog("Установка даты производства - " + responseBody);
            }
            else
            {
                string errString = $"ClearBuffer Send prodDate Ошибка: {response5.StatusCode} - {response5.ReasonPhrase}";
                throw new Exception(errString);
            }
            // установка номера заказа      GL55 - batch number = orderNumber   
            request = $"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!GL55|{orderNumber}&timeout=600";
            ToLog("6 - " + request);

            using HttpResponseMessage response6 = await client.GetAsync(request);

            if (response6.IsSuccessStatusCode)
            {
                string responseBody = await response6.Content.ReadAsStringAsync();
                ToLog("Установка номера заказа - "  + responseBody);
            }
            else
            {
                string errString = $"ClearBuffer Send orderNumber Ошибка: {response6.StatusCode} - {response6.ReasonPhrase}";
                throw new Exception(errString);
            }
            //// обнулить Total2     XW07|2 - 2 - total2  - 18-12-2026 - велено убрать
            //request = $"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!XW07|2&timeout=600";
            //ToLog("7 - " + request);

            //using HttpResponseMessage response7 = await client.GetAsync(request);

            //if (response7.IsSuccessStatusCode)
            //{
            //    string responseBody = await response7.Content.ReadAsStringAsync();
            //    ToLog("Сброс суммы1 - " + responseBody);
            //}
            //else
            //{
            //    string errString = $"ClearBuffer Clear Total1 Ошибка: {response7.StatusCode} - {response7.ReasonPhrase}";
            //    throw new Exception(errString);
            //}

        }
        //--- выключить уникальные данные -------------------
        static async Task CodesOff()
        {
            string request;
            HttpClient client = new HttpClient();

            request = $"http://{connectServiceIp}:2020/ConnectService/json/SendMessage?connectName={glpName}&message=A!GW7D|0&timeout=600";
            ToLog("1 - " + request);

            using HttpResponseMessage response = await client.GetAsync(request);
            if (response.IsSuccessStatusCode)              // Проверка успешности ответа
            {
                string responseBody = await response.Content.ReadAsStringAsync();
                ToLog("Выключение кодов - " + responseBody);
            }
            else
            {
                string errString = $"Codes Off Ошибка: {response.StatusCode} - {response.ReasonPhrase}";
                throw new Exception(errString);
            }
        }
        //-------------------------------------------------
        
    }
}


