namespace OgrenciDanismanlik.Application.InfoForms;

/// <summary>Ülke ve seçilebilir şehirleri. Türkiye'nin şehir listesi boştur: Türkiye için 81 il (<see cref="Provinces"/>) kullanılır.</summary>
public sealed record CountryItem(string Code, string Name, IReadOnlyList<string> Cities);

/// <summary>
/// "Ailenin yaşadığı yer" için ülke ve şehir listesi (Salı revizyonu, madde 1). Serbest yazım kapalıdır: yazım farkı olmasın,
/// filtrelenebilsin diye ülke kodu ve listedeki şehir adı saklanır. Türkiye için mevcut 81 il alanı (plaka kodu) kullanılır;
/// yaygın ülkelerde ana şehirler, diğerlerinde başkent ve büyük şehirler listelenir.
/// Kodlar ISO 3166-1 alpha-2'dir; ISO'da olmayan ikisi için yaygın kullanılan kullanıcı tanımlı kodlar seçildi:
/// XK = Kosova, XC = Kuzey Kıbrıs Türk Cumhuriyeti. Liste değişmeyen bir başvuru verisi olduğu için kodda tutulur
/// ve Türkçe alfabe sırasıyla yazılmıştır (sunucunun dil ayarından bağımsız olsun diye çalışırken sıralanmaz).
/// </summary>
public static class Countries
{
    public const string TurkeyCode = "TR";
    public const int CodeMaxLength = 2;
    public const int CityMaxLength = 60;

    // Biçim: "kod|ad|şehir;şehir;..." (ilk şehir başkent ya da en büyük şehir)
    private static readonly string[] Data =
    [
        "AF|Afganistan|Kabil;Herat;Kandahar;Mezar-ı Şerif;Celalabad",
        "DE|Almanya|Berlin;Hamburg;Münih;Köln;Frankfurt;Stuttgart;Düsseldorf;Dortmund;Essen;Bremen;Hannover;Nürnberg;Duisburg;Bochum;Wuppertal;Mannheim;Bielefeld;Bonn",
        "US|Amerika Birleşik Devletleri|Washington;New York;Los Angeles;Chicago;Houston;Phoenix;Philadelphia;San Antonio;San Diego;Dallas;Boston;Miami;Atlanta;Seattle;San Francisco;Paterson",
        "AD|Andorra|Andorra la Vella",
        "AO|Angola|Luanda;Huambo",
        "AG|Antigua ve Barbuda|Saint John's",
        "AR|Arjantin|Buenos Aires;Córdoba;Rosario",
        "AL|Arnavutluk|Tiran;Dıraç;Avlonya;İşkodra;Elbasan",
        "AU|Avustralya|Kanberra;Sidney;Melbourne;Brisbane;Perth;Adelaide",
        "AT|Avusturya|Viyana;Graz;Linz;Salzburg;Innsbruck;Bregenz;Klagenfurt",
        "AZ|Azerbaycan|Bakü;Gence;Sumgayıt;Nahçıvan;Mingeçevir;Şeki;Lenkeran",
        "BS|Bahamalar|Nassau",
        "BH|Bahreyn|Manama",
        "BD|Bangladeş|Dakka;Çittagong;Khulna",
        "BB|Barbados|Bridgetown",
        "BY|Belarus|Minsk;Gomel;Brest",
        "BE|Belçika|Brüksel;Anvers;Gent;Charleroi;Liège;Genk;Hasselt",
        "BZ|Belize|Belmopan;Belize City",
        "BJ|Benin|Porto-Novo;Cotonou",
        "AE|Birleşik Arap Emirlikleri|Abu Dabi;Dubai;Şarika",
        "GB|Birleşik Krallık|Londra;Birmingham;Manchester;Liverpool;Leeds;Glasgow;Edinburgh;Bristol;Sheffield;Cardiff;Belfast",
        "BO|Bolivya|Sucre;La Paz;Santa Cruz",
        "BA|Bosna-Hersek|Saraybosna;Banja Luka;Tuzla;Zenica;Mostar",
        "BW|Botsvana|Gaborone",
        "BR|Brezilya|Brasília;São Paulo;Rio de Janeiro;Salvador",
        "BN|Brunei|Bandar Seri Begawan",
        "BG|Bulgaristan|Sofya;Filibe;Varna;Burgaz;Rusçuk;Kırcaali;Şumnu;Razgrad;Eski Zağra",
        "BF|Burkina Faso|Vagadugu",
        "BI|Burundi|Gitega;Bujumbura",
        "BT|Butan|Thimphu",
        "CV|Cabo Verde|Praia",
        "DZ|Cezayir|Cezayir;Oran;Konstantin",
        "DJ|Cibuti|Cibuti",
        "TD|Çad|Encamena",
        "CZ|Çekya|Prag;Brno;Ostrava",
        "CN|Çin|Pekin;Şanghay;Guangzhou;Shenzhen;Urumçi;Kaşgar",
        "DK|Danimarka|Kopenhag;Aarhus;Odense;Aalborg",
        "CD|Demokratik Kongo Cumhuriyeti|Kinşasa;Lubumbashi",
        "TL|Doğu Timor|Dili",
        "DO|Dominik Cumhuriyeti|Santo Domingo",
        "DM|Dominika|Roseau",
        "EC|Ekvador|Quito;Guayaquil",
        "GQ|Ekvator Ginesi|Malabo",
        "SV|El Salvador|San Salvador",
        "ID|Endonezya|Cakarta;Surabaya;Bandung;Medan",
        "ER|Eritre|Asmara",
        "AM|Ermenistan|Erivan;Gümrü",
        "EE|Estonya|Tallinn;Tartu",
        "SZ|Esvatini|Mbabane",
        "ET|Etiyopya|Addis Ababa",
        "MA|Fas|Rabat;Kazablanka;Fes;Marakeş;Tanca",
        "FJ|Fiji|Suva",
        "CI|Fildişi Sahili|Yamoussoukro;Abidjan",
        "PH|Filipinler|Manila;Quezon City;Davao",
        "PS|Filistin|Ramallah;Gazze;El Halil;Nablus;Kudüs",
        "FI|Finlandiya|Helsinki;Espoo;Tampere;Turku",
        "FR|Fransa|Paris;Marsilya;Lyon;Strazburg;Toulouse;Nice;Nantes;Bordeaux;Lille;Montpellier;Mulhouse",
        "GA|Gabon|Libreville",
        "GM|Gambiya|Banjul",
        "GH|Gana|Akra;Kumasi",
        "GN|Gine|Konakri",
        "GW|Gine-Bissau|Bissau",
        "GD|Grenada|Saint George's",
        "GT|Guatemala|Guatemala City",
        "GY|Guyana|Georgetown",
        "ZA|Güney Afrika|Pretoria;Johannesburg;Cape Town;Durban",
        "KR|Güney Kore|Seul;Busan;İnçon",
        "SS|Güney Sudan|Cuba",
        "GE|Gürcistan|Tiflis;Batum;Kutaisi;Rustavi;Ahıska",
        "HT|Haiti|Port-au-Prince",
        "HR|Hırvatistan|Zagreb;Split;Rijeka",
        "IN|Hindistan|Yeni Delhi;Mumbai;Bangalor;Kalküta;Haydarabad;Chennai",
        "NL|Hollanda|Amsterdam;Rotterdam;Lahey;Utrecht;Eindhoven;Groningen;Tilburg;Almere;Arnhem;Zaandam",
        "HN|Honduras|Tegucigalpa",
        "IQ|Irak|Bağdat;Erbil;Kerkük;Musul;Basra;Süleymaniye;Necef;Kerbela;Telafer;Duhok",
        "IR|İran|Tahran;Tebriz;Meşhed;İsfahan;Şiraz;Urmiye;Kum;Erdebil;Kerec",
        "IE|İrlanda|Dublin;Cork",
        "ES|İspanya|Madrid;Barselona;Valensiya;Sevilla;Malaga",
        "IL|İsrail|Kudüs;Tel Aviv;Hayfa",
        "SE|İsveç|Stockholm;Göteborg;Malmö;Uppsala",
        "CH|İsviçre|Bern;Zürih;Cenevre;Basel;Lozan;Winterthur;St. Gallen;Luzern",
        "IT|İtalya|Roma;Milano;Napoli;Torino;Palermo;Cenova;Bologna;Floransa;Venedik",
        "IS|İzlanda|Reykjavik",
        "JM|Jamaika|Kingston",
        "JP|Japonya|Tokyo;Osaka;Yokohama;Nagoya;Kyoto",
        "KH|Kamboçya|Phnom Penh",
        "CM|Kamerun|Yaounde;Douala",
        "CA|Kanada|Ottawa;Toronto;Montreal;Vancouver;Calgary;Edmonton",
        "ME|Karadağ|Podgorica;Nikşik;Bar;Rozaye",
        "QA|Katar|Doha",
        "KZ|Kazakistan|Astana;Almatı;Şımkent;Türkistan;Karaganda;Aktöbe",
        "KE|Kenya|Nairobi;Mombasa",
        "CY|Kıbrıs Cumhuriyeti|Lefkoşa;Limasol;Larnaka;Baf",
        "KG|Kırgızistan|Bişkek;Oş;Celalabad;Karakol;Narın;Talas",
        "KI|Kiribati|Güney Tarawa",
        "CO|Kolombiya|Bogota;Medellin;Cali",
        "KM|Komorlar|Moroni",
        "CG|Kongo Cumhuriyeti|Brazzaville",
        "XK|Kosova|Priştine;Prizren;Mitroviça;İpek;Gilan;Yakova",
        "CR|Kosta Rika|San José",
        "KW|Kuveyt|Kuveyt",
        "XC|Kuzey Kıbrıs Türk Cumhuriyeti|Lefkoşa;Gazimağusa;Girne;Güzelyurt;İskele;Lefke",
        "KP|Kuzey Kore|Pyongyang",
        "MK|Kuzey Makedonya|Üsküp;Kumanova;Manastır;Kalkandelen;Gostivar;Ohri;Struga",
        "CU|Küba|Havana",
        "LA|Laos|Vientiane",
        "LS|Lesotho|Maseru",
        "LV|Letonya|Riga",
        "LR|Liberya|Monrovia",
        "LY|Libya|Trablus;Bingazi;Misrata",
        "LI|Lihtenştayn|Vaduz",
        "LT|Litvanya|Vilnius;Kaunas",
        "LB|Lübnan|Beyrut;Trablusşam;Sayda",
        "LU|Lüksemburg|Lüksemburg",
        "HU|Macaristan|Budapeşte;Debrecen;Segedin",
        "MG|Madagaskar|Antananarivo",
        "MW|Malavi|Lilongwe;Blantyre",
        "MV|Maldivler|Male",
        "MY|Malezya|Kuala Lumpur;Putrajaya;Johor Bahru;George Town",
        "ML|Mali|Bamako",
        "MT|Malta|Valletta",
        "MH|Marshall Adaları|Majuro",
        "MU|Mauritius|Port Louis",
        "MX|Meksika|Meksiko;Guadalajara;Monterrey",
        "EG|Mısır|Kahire;İskenderiye;Giza;Port Said",
        "FM|Mikronezya|Palikir",
        "MN|Moğolistan|Ulan Batur;Erdenet",
        "MD|Moldova|Kişinev;Komrat;Belts;Çadır-Lunga",
        "MC|Monako|Monako",
        "MR|Moritanya|Nouakchott",
        "MZ|Mozambik|Maputo",
        "MM|Myanmar|Neypyidaw;Yangon;Mandalay",
        "NA|Namibya|Windhoek",
        "NR|Nauru|Yaren",
        "NP|Nepal|Katmandu",
        "NE|Nijer|Niamey",
        "NG|Nijerya|Abuja;Lagos;Kano",
        "NI|Nikaragua|Managua",
        "NO|Norveç|Oslo;Bergen;Trondheim;Drammen;Stavanger",
        "CF|Orta Afrika Cumhuriyeti|Bangui",
        "UZ|Özbekistan|Taşkent;Semerkant;Buhara;Namangan;Fergana;Andican;Hive;Nukus",
        "PK|Pakistan|İslamabad;Karaçi;Lahor;Ravalpindi;Peşaver",
        "PW|Palau|Ngerulmud",
        "PA|Panama|Panama",
        "PG|Papua Yeni Gine|Port Moresby",
        "PY|Paraguay|Asunción",
        "PE|Peru|Lima",
        "PL|Polonya|Varşova;Krakov;Wroclaw;Gdańsk",
        "PT|Portekiz|Lizbon;Porto",
        "RO|Romanya|Bükreş;Köstence;Kluj;Yaş;Mecidiye;Tulça",
        "RW|Ruanda|Kigali",
        "RU|Rusya|Moskova;Saint Petersburg;Kazan;Ufa;Novosibirsk;Yekaterinburg;Krasnodar;Rostov;Soçi;Mahaçkale;Grozni;Nalçik",
        "KN|Saint Kitts ve Nevis|Basseterre",
        "LC|Saint Lucia|Castries",
        "VC|Saint Vincent ve Grenadinler|Kingstown",
        "WS|Samoa|Apia",
        "SM|San Marino|San Marino",
        "ST|São Tomé ve Príncipe|São Tomé",
        "SN|Senegal|Dakar",
        "SC|Seyşeller|Victoria",
        "RS|Sırbistan|Belgrad;Novi Sad;Niş;Yeni Pazar",
        "SL|Sierra Leone|Freetown",
        "SG|Singapur|Singapur",
        "SK|Slovakya|Bratislava;Koşice",
        "SI|Slovenya|Lubliana;Maribor",
        "SB|Solomon Adaları|Honiara",
        "SO|Somali|Mogadişu;Hargeysa;Kismayo",
        "LK|Sri Lanka|Sri Jayawardenepura Kotte;Kolombo",
        "SD|Sudan|Hartum;Omdurman;Port Sudan",
        "SR|Surinam|Paramaribo",
        "SY|Suriye|Şam;Halep;Humus;Hama;Lazkiye;İdlib;Rakka;Deyrizor;Haseke;Kamışlı;Azez;Cerablus",
        "SA|Suudi Arabistan|Riyad;Cidde;Mekke;Medine;Dammam",
        "CL|Şili|Santiago;Valparaíso",
        "TJ|Tacikistan|Duşanbe;Hucend;Kulob",
        "TZ|Tanzanya|Dodoma;Darüsselam",
        "TH|Tayland|Bangkok;Chiang Mai",
        "TW|Tayvan|Taipei;Kaohsiung",
        "TG|Togo|Lome",
        "TO|Tonga|Nukualofa",
        "TT|Trinidad ve Tobago|Port of Spain",
        "TN|Tunus|Tunus;Sfaks;Susa",
        "TV|Tuvalu|Funafuti",
        "TM|Türkmenistan|Aşkabat;Türkmenabat;Daşoğuz;Mari;Balkanabat;Türkmenbaşı",
        "UG|Uganda|Kampala",
        "UA|Ukrayna|Kiev;Harkiv;Odessa;Lviv;Dnipro;Zaporijya",
        "OM|Umman|Maskat",
        "UY|Uruguay|Montevideo",
        "JO|Ürdün|Amman;Zerka;İrbid",
        "VU|Vanuatu|Port Vila",
        "VA|Vatikan|Vatikan",
        "VE|Venezuela|Karakas;Maracaibo",
        "VN|Vietnam|Hanoi;Ho Chi Minh",
        "YE|Yemen|Sana;Aden;Taiz",
        "NZ|Yeni Zelanda|Wellington;Auckland;Christchurch",
        "GR|Yunanistan|Atina;Selanik;Gümülcine;İskeçe;Kavala;Dedeağaç;Patras",
        "ZM|Zambiya|Lusaka",
        "ZW|Zimbabve|Harare",
    ];

    /// <summary>Türkiye en başta, ardından diğer ülkeler alfabetik.</summary>
    public static readonly IReadOnlyList<CountryItem> All =
        new[] { new CountryItem(TurkeyCode, "Türkiye", []) }
            .Concat(Data.Select(line =>
            {
                var parts = line.Split('|');
                return new CountryItem(parts[0], parts[1], parts[2].Split(';'));
            }))
            .ToList();

    private static readonly Dictionary<string, CountryItem> ByCode = All.ToDictionary(c => c.Code);

    public static CountryItem? Find(string? code) => code is not null ? ByCode.GetValueOrDefault(code) : null;

    public static bool IsValid(string code) => ByCode.ContainsKey(code);

    /// <summary>Şehir bu ülkenin listesinde mi (birebir; serbest yazım kabul edilmez).</summary>
    public static bool IsValidCity(string code, string city) =>
        Find(code) is { } country && country.Cities.Contains(city);

    /// <summary>
    /// Ailenin yaşadığı yerin ekrandaki adı: Türkiye için il adı ("Konya"), diğer ülkeler için "Berlin, Almanya".
    /// Ülke kodu boşsa (eski kayıt ya da ülke sormayan istemci) Türkiye sayılır.
    /// </summary>
    public static string? DescribeLocation(string? countryCode, int? provinceCode, string? city)
    {
        if (countryCode is null or TurkeyCode)
        {
            return Provinces.NameOf(provinceCode);
        }
        var country = Find(countryCode)?.Name;
        return city is null ? country : $"{city}, {country}";
    }
}
