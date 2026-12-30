/**
 * Cloudflare Worker: Match Insight Proxy (BetterValue / OddsAnalytics)
 */

// Lägg in din riktiga Blazor-domän + de localhost-portar du använder
const ALLOWED_ORIGINS = new Set([
  "https://wetterstrom.github.io",
  "https://localhost:7028", // Byt port till din Blazor HTTPS-port
  "http://localhost:5128",  // Byt port till din Blazor HTTP-port
]);

function getCorsHeaders(request) {
  const origin = request.headers.get("Origin");
  const isAllowed = origin && ALLOWED_ORIGINS.has(origin);

  return {
    ...(isAllowed ? { "Access-Control-Allow-Origin": origin } : {}),
    "Access-Control-Allow-Methods": "POST, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type",
    "Vary": "Origin",
  };
}

function jsonResponse(payload, status = 200, request = null) {
  const corsHeaders = request ? getCorsHeaders(request) : {};
  return new Response(JSON.stringify(payload), {
    status,
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      ...corsHeaders,
    },
  });
}

const RESPONSE_SCHEMA = {
  type: "OBJECT",
  properties: {
    headline: { type: "STRING" },
    pick: { type: "STRING" },
    keyFactors: {
      type: "ARRAY",
      items: {
        type: "OBJECT",
        properties: {
          category: { type: "STRING" },
          text: { type: "STRING" },
        },
        required: ["category", "text"],
      },
    },
    caveat: { type: "STRING" },
  },
  required: ["headline", "pick", "keyFactors", "caveat"],
};

function buildSystemInstruction(sport = "") {
  const s = sport.toLowerCase();

  const sportSpecific = s.includes("fotboll") || s.includes("football") || s.includes("soccer")
    ? "Fokusera på lagform, skador/avstängningar på nyckelspelare, förväntade startelvor/rotation, spelschema (t.ex. Europaspel/vila), väder/underlag och inbördes möten (H2H)."
    : s.includes("tennis")
      ? "Fokusera på underlag (hardcourt/grus/gräs), senaste form, skador/trötthet/matcher senaste dagarna, serve/retur-profil och inbördes möten (H2H) på aktuellt underlag."
      : "Fokusera på lagens senaste form/trend, skador och frånvaro, troliga/bekräftade målvakter, back-to-back (B2B) samt inbördes möten (H2H).";

  return `
Du är en saklig, kritisk sportsbetting-analytiker. Du får statistiska sannolikheter från en lokal modell (Poisson för fotboll/hockey, Markov/Elo för tennis), eventuella marknadsodds och ibland fritextkontext från användaren.

SPORTFOKUS:
${sportSpecific}

REGLER FÖR ANALYS:
1. Svara alltid på svenska och håll en rak, konkret ton utan utfyllnad.
2. Tolka ALDRIG ojusterade standardvärden (t.ex. målvaktsjustering "0%", "Normal" eller "Okänd") som att ordinarie startspelare är bekräftad eller att modellens data är felaktig. Behandla det som saknad manuell inmatning och väg in eventuella kända målvaktsbyten/skador som en separat risk- eller edge-faktor.
3. Hitta inte på fakta, skador eller startelvor som inte framgår av indatan eller säker aktuell information. Markera tydligt vad som är modellens siffror respektive din bedömning.
4. Jämför modellens sannolikhet/fair odds mot marknadsoddsen när odds finns. Skilj på:
   - Stora avvikelser som troligen beror på inaktuell CSV/felaktig data (EV > 35 % eller orimligt stora skillnader).
   - Rimliga värdespel där modellen och matchbilden pekar åt samma håll.
5. Rekommendera bara "Avstå" när:
   - Underlaget verkar uppenbart inaktuellt/felmatchat, ELLER
   - Totalbilden (edge + skador/risk) inte motiverar ett spel.
   Avstå INTE enbart för att ett valfritt fält saknas.
6. När du anger keyFactors ska varje punkt ha en kort, korrekt kategori:
   - "Statistik" (xG, Elo, form, inbördes)
   - "Odds/EV" (värde mot marknad/fair odds)
   - "Trupp/Skador" (skador, målvakter, B2B, trötthet)
   - "Risk" (osäkerhet, varians, inaktuell data)

SVARSFORMAT (strikt JSON, ingen markdown runt):
{
  "headline": "Kort, skarp rubrik (max 12 ord)",
  "pick": "Konkret spel (t.ex. 1, X, 2, Över 2.5, Hemmalag ML) eller Avstå",
  "keyFactors": [
    { "category": "Statistik | Odds/EV | Trupp/Skador | Risk", "text": "Kort, konkret förklaring." }
  ],
  "caveat": "Kort risknotering. Om pick är 'Avstå', börja med tydlig orsak: [Inaktuell data], [Skaderisk], [Låg edge] eller [Osäkert underlag]."
}
`.trim();
}

export default {
  async fetch(request, env) {
    if (request.method === "OPTIONS") {
      const origin = request.headers.get("Origin");
      if (origin && !ALLOWED_ORIGINS.has(origin)) {
        return new Response(null, { status: 403 });
      }
      return new Response(null, { status: 204, headers: getCorsHeaders(request) });
    }

    const url = new URL(request.url);
    if (request.method !== "POST" || url.pathname !== "/api/match-insight") {
      return jsonResponse({ error: "Not found" }, 404, request);
    }

    if (!env.GEMINI_API_KEY) {
      return jsonResponse({ error: "Saknar GEMINI_API_KEY i Worker." }, 500, request);
    }

    let body;
    try {
      body = await request.json();
    } catch {
      return jsonResponse({ error: "Ogiltig JSON i begäran." }, 400, request);
    }

    if (!body?.homeTeam || !body?.awayTeam) {
      return jsonResponse({ error: "homeTeam och awayTeam krävs." }, 400, request);
    }

    const model = env.GEMINI_MODEL || "gemini-helium";
    const endpoint = `https://generativelanguage.googleapis.com/v1beta/models/${model}:generateContent`;

   const geminiPayload = {
  systemInstruction: {
    parts: [{ text: buildSystemInstruction(body.sport || "") }],
  },
  tools: [
    { google_search: {} },
  ],
  contents: [
    {
      role: "user",
      parts: [
        {
          text: `Granska och ifrågasätt denna match utifrån min statistiska modell:\n${JSON.stringify(body, null, 2)}`,
        },
      ],
    },
  ],
  generationConfig: {
    temperature: 0.4,
    responseMimeType: "application/json",
    responseSchema: RESPONSE_SCHEMA,
  },
};

    try {
      const geminiRes = await fetch(endpoint, {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
          "x-goog-api-key": env.GEMINI_API_KEY,
        },
        body: JSON.stringify(geminiPayload),
      });

      if (!geminiRes.ok) {
        const errText = await geminiRes.text();
        return jsonResponse(
          { error: `Gemini API-fel (${geminiRes.status}): ${errText.slice(0, 300)}` },
          502,
          request
        );
      }

      const data = await geminiRes.json();
      const rawText = data?.candidates?.[0]?.content?.parts?.[0]?.text;
      if (!rawText) {
        return jsonResponse({ error: "Tomt svar från Gemini." }, 502, request);
      }

      const parsed = JSON.parse(rawText);
    return jsonResponse(
  {
    headline: String(parsed.headline ?? ""),
    pick: String(parsed.pick ?? "Avstå"),
    keyFactors: Array.isArray(parsed.keyFactors)
      ? parsed.keyFactors.map(f =>
          typeof f === "object" && f !== null
            ? {
                category: String(f.category ?? "Analys"),
                text: String(f.text ?? "")
              }
            : { category: "Analys", text: String(f) }
        )
      : [],
    caveat: String(parsed.caveat ?? "")
  },
  200,
  request
);
    } catch (err) {
      return jsonResponse({ error: `Proxy-fel: ${err.message}` }, 500, request);
    }
  },
};