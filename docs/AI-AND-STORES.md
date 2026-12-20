# Turning on real AI and Etsy

Until keys are added the app uses **stand-in AI**: it draws simple placeholder line art, writes placeholder
text, costs nothing and makes no network calls. Every screen and step works, so you can try the whole flow.

## AI: the easy way, in Settings

Sign in with the owner's account (the first one made), open **Settings → AI service**, choose
"OpenAI, or a service with the same API", paste the API key, check the model names and prices, and save.

- The key is stored **encrypted** in the database with ASP.NET Core data protection. The encryption keys
  live in `/var/bookstudio/keys` (only the `bookstudio` user can read them), so a database copy or a
  backup alone can't reveal the API key. Back up that folder too if you want restored backups to keep the key.
- The screen never shows the key again, only its last 4 characters.
- Only the first account can change it. The other account sees what is in use.
- The web app uses it at once; the night jobs pick it up within 30 seconds. No restart needed.
- If the server's encryption keys are lost, Settings says so and asks for the key again.

## The server env file (still works)

Before anything is saved in Settings, the values below are used. Settings overrides them once saved, and
"Use the server file instead" goes back to them. Keys go in `/etc/bookstudio/bookstudio.env` on the VPS
(never in the repository), then:

```bash
sudo systemctl restart bookstudio-web bookstudio-worker
```

## AI (OpenAI, or any service with the same API)

```bash
Ai__Provider=OpenAi
Ai__OpenAi__ApiKey=sk-...
# Optional: other models or another OpenAI-compatible service
# Ai__OpenAi__BaseUrl=https://api.openai.com/v1/
# Ai__OpenAi__TextModel=gpt-6.1-terra
# Ai__OpenAi__VisionModel=gpt-6.1-terra
# Ai__OpenAi__ImageModel=gpt-image-2.6-flare
# Prices used for the spending guards (US dollars), check the provider's price page:
# Ai__OpenAi__TextInputUsdPerMillion=1.00
# Ai__OpenAi__TextOutputUsdPerMillion=5.00
# Ai__OpenAi__ImageMediumUsd=0.05
# Ai__UsdToInr=90
```

Settings → AI service shows which provider is in use and whether the key is set (never the key itself).
If a different provider is chosen (for example Claude for text), it is one new class behind `ITextModel`.

Spending guards work the same with real AI: the monthly limit (₹9,500) and per-book limits (₹150 colouring,
₹300 story) are checked before every paid call, and can be changed in Settings. Also set a hard monthly limit
in the provider's own billing page (the plan says ₹10,000).

## Etsy (draft listings)

Create an app at etsy.com/developers, connect your shop once with OAuth (scopes `listings_w listings_r`), then add:

```bash
Etsy__ApiKey=<keystring>:<shared secret>
Etsy__RefreshToken=<refresh token from the first connection>
Etsy__ShopId=<your shop id>
# Etsy__TaxonomyId=1874   # category for the listing
```

The app refreshes the token itself and keeps the newest refresh token in the database. It only ever creates
**drafts**; you check each one and press Publish in Etsy. Without these values, publishing to Etsy is pretended and
the Today screen says so.

## Store rules

Weekly caps and week start times are in `src/bookstudio.json` (`Stores`), not in code. KDP: 2 new titles per
format per week, the week starts Sunday 00:00 UTC (5:30 AM Monday in India). Any value can be overridden on the
server, for example `Stores__0__WeeklyCaps__Paperback=1`.
