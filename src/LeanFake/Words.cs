namespace LeanFake;

/// <summary>The word lists of this library. They are original and ASCII only.</summary>
internal static class Words
{
    public static readonly string[] FirstNames =
    [
        "Ada", "Alma", "Amir", "Ana", "Anders", "Anika", "Arlo", "Astrid", "Bea", "Bram", "Bruno", "Carmen",
        "Cato", "Celia", "Chidi", "Clara", "Dara", "Desmond", "Dina", "Edith", "Elias", "Elsa", "Emeka", "Enzo",
        "Esme", "Farah", "Felix", "Freya", "Gideon", "Greta", "Hana", "Hugo", "Ida", "Imani", "Ingrid", "Ivo",
        "Jonas", "Juno", "Kai", "Kenji", "Lars", "Leila", "Lena", "Linus", "Mabel", "Marek", "Mira", "Nadia",
        "Nils", "Noor", "Odette", "Omar", "Otis", "Petra", "Priya", "Quinn", "Rafael", "Rosa", "Samir", "Silas",
        "Tessa", "Theo", "Uma", "Yusuf",
    ];

    public static readonly string[] LastNames =
    [
        "Abbott", "Adeyemi", "Alvarez", "Anand", "Barlow", "Becker", "Bianchi", "Bishop", "Castillo", "Chen", "Cole",
        "Costa", "Dalton", "Diaz", "Dubois", "Ellison", "Eriksen", "Farrow", "Fischer", "Fontaine", "Garner", "Gupta",
        "Haddad", "Hale", "Holm", "Ibarra", "Iyer", "Jansen", "Jensen", "Kaplan", "Keller", "Kowalski", "Lind",
        "Lombardi", "Marsh", "Mbeki", "Mercer", "Moreau", "Nakamura", "Novak", "Nyberg", "Okafor", "Ortega", "Osman",
        "Park", "Petrov", "Quigley", "Ramos", "Reyes", "Rossi", "Sato", "Schmidt", "Silva", "Sorensen", "Tanaka",
        "Thorne", "Ueda", "Vance", "Vargas", "Weber", "Whitlock", "Yilmaz", "Zamora", "Ziegler",
    ];

    // RFC 2606 reserves these domains.
    public static readonly string[] MailDomains = ["@example.com", "@example.org", "@example.net"];

    public static readonly string[] Adjectives =
    [
        "amber", "bold", "brave", "bright", "calm", "clear", "crisp", "deep", "early", "fair", "gentle", "golden",
        "grand", "green", "keen", "kind", "late", "light", "little", "lucky", "mild", "north", "open", "plain", "proud",
        "quick", "quiet", "silver", "steady", "still", "warm", "wild",
    ];

    public static readonly string[] Nouns =
    [
        "acorn", "anchor", "arbor", "bay", "beacon", "bridge", "brook", "canyon", "cedar", "cliff", "cove", "creek",
        "delta", "dune", "ember", "falcon", "fern", "field", "forge", "grove", "harbor", "heron", "island", "lantern",
        "maple", "meadow", "mill", "orchard", "pebble", "ridge", "river", "summit",
    ];

    public static readonly string[] ProductAdjectives =
    [
        "Adjustable", "Classic", "Compact", "Curved", "Deluxe", "Durable", "Everyday", "Folding", "Handmade", "Heavy",
        "Large", "Light", "Matte", "Mini", "Modern", "Narrow", "Portable", "Quiet", "Rounded", "Rustic", "Slim", "Smart",
        "Sturdy", "Vintage",
    ];

    public static readonly string[] Materials =
    [
        "Aluminum", "Bamboo", "Birch", "Brass", "Canvas", "Ceramic", "Clay", "Copper", "Cork", "Cotton", "Felt", "Glass",
        "Iron", "Leather", "Linen", "Marble", "Oak", "Paper", "Rubber", "Slate", "Steel", "Walnut", "Wicker", "Wool",
    ];

    public static readonly string[] Products =
    [
        "Backpack", "Basket", "Bench", "Blanket", "Bottle", "Bowl", "Cabinet", "Chair", "Clock", "Desk", "Frame", "Jug",
        "Kettle", "Lamp", "Mirror", "Mug", "Notebook", "Planter", "Rug", "Shelf", "Stool", "Table", "Tray", "Vase",
    ];

    public static readonly string[] Trades =
    [
        "Analytics", "Builders", "Catering", "Design", "Electric", "Energy", "Farms", "Foods", "Freight", "Gardens",
        "Health", "Hardware", "Insurance", "Labs", "Legal", "Logistics", "Marine", "Media", "Metals", "Motors", "Optics",
        "Outfitters", "Paper", "Pharmacy", "Plumbing", "Printing", "Robotics", "Software", "Studios", "Textiles",
        "Travel", "Windows",
    ];

    public static readonly string[] CompanySuffixes = ["Co", "Group", "Inc", "LLC", "Ltd", "Partners", "Sons", "Works"];

    public static readonly string[] AccountOwners =
        ["Business", "Everyday", "Family", "Holiday", "Household", "Joint", "Personal", "Reserve", "Shared", "Travel"];

    public static readonly string[] AccountKinds =
        ["Brokerage", "Cash", "Checking", "Credit Card", "Investment", "Loan", "Mortgage", "Retirement", "Savings"];

    public static readonly string[] Lorem =
    [
        "about", "after", "again", "apple", "autumn", "basket", "before", "between", "bird", "book", "branch", "bread",
        "cloud", "corner", "dinner", "door", "evening", "every", "far", "feather", "floor", "flower", "garden", "glass",
        "hill", "house", "inside", "kitchen", "ladder", "leaf", "letter", "long", "market", "minute", "morning",
        "mountain", "near", "never", "night", "often", "orange", "outside", "over", "paint", "pencil", "quiet", "rain",
        "road", "round", "salt", "seven", "shadow", "slow", "small", "stone", "story", "street", "summer", "table",
        "under", "water", "window", "winter", "yellow",
    ];

    public static readonly string[] TechNouns =
    [
        "adapter", "backup", "buffer", "bus", "cache", "certificate", "cluster", "compiler", "container", "cursor",
        "daemon", "database", "driver", "endpoint", "gateway", "index", "kernel", "log", "network", "packet", "parser",
        "pipeline", "proxy", "queue", "router", "scheduler", "sensor", "server", "socket", "thread", "token", "webhook",
    ];

    public static readonly string[] TechAdjectives =
    [
        "asynchronous", "atomic", "binary", "cached", "compressed", "digital", "distributed", "encrypted", "idempotent",
        "immutable", "incremental", "indexed", "local", "multiplexed", "nested", "optical", "parallel", "persistent",
        "portable", "redundant", "remote", "scalable", "serverless", "stateless", "streaming", "synthetic", "threaded",
        "transient", "typed", "virtual", "volatile", "wireless",
    ];

    public static readonly string[] Cities =
    [
        "Alderbrook", "Ashford", "Bellhaven", "Birchwood", "Briar Glen", "Cedar Falls", "Clearwater", "Coldspring",
        "Dunmore", "Eastvale", "Elmhurst", "Fairhaven", "Fernley", "Glenwood", "Greenport", "Harborview", "Hillcrest",
        "Ironwood", "Juniper Bay", "Kingsbridge", "Lakemont", "Lindenfield", "Maple Ridge", "Marlow", "Millbrook",
        "Northgate", "Oakdale", "Pine Hollow", "Queensbury", "Redstone", "Riverton", "Rosewood", "Saltmarsh",
        "Silver Lake", "Southport", "Stonebridge", "Thornbury", "Westfield", "Willow Creek", "Windermere",
    ];
}
