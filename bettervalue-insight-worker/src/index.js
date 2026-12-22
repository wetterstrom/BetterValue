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
    keyFactors: {
      type: "ARRAY",
      items: { type: "STRING" },
    },
    caveat: { type: "STRING" },
  },
  required: ["headline", "keyFactors", "caveat"],
};

const SYSTEM_INSTRUCTION = `
Du är en saklig sportsbetting-analytiker som hjälper användaren att tolka resultatet från en Poisson-modell.
Skriv alltid på svenska.

Regler:
1. Hitta ALDRIG på skador, målvaktsstarter, statistik, sviter eller formtrender som inte finns i indata.
2. Om extraContext saknas, analysera enbart utifrån Poisson-siffrorna, B2B-flaggorna och målvaktsjusteringarna.
3. Dubbelräkna inte: B2B och målvaktsjusteringar är redan inbakade i xG-siffrorna. Förklara hur de påverkar tolkningen utan att lägga till nya procentsatser.
4. Var kortfattad och beslutsinriktad.
`.trim();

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

    const model = env.GEMINI_MODEL || "gemini-2.5-flash";
    const endpoint = `https://generativelanguage.googleapis.com/v1beta/models/${model}:generateContent`;

    const geminiPayload = {
      systemInstruction: {
        parts: [{ text: SYSTEM_INSTRUCTION }],
      },
      contents: [
        {
          role: "user",
          parts: [
            {
              text: `Analysera denna match utifrån Poisson-modellen:\n${JSON.stringify(body, null, 2)}`,
            },
          ],
        },
      ],
      generationConfig: {
        temperature: 0.3,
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
          keyFactors: Array.isArray(parsed.keyFactors) ? parsed.keyFactors.map(String) : [],
          caveat: String(parsed.caveat ?? ""),
        },
        200,
        request
      );
    } catch (err) {
      return jsonResponse({ error: `Proxy-fel: ${err.message}` }, 500, request);
    }
  },
};