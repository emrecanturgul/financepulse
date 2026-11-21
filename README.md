# finpulse

real-time financial analysis and forecasting for smes, built entirely on the .net ecosystem.

> 🚧 in development · graduation project, çomü computer engineering

## what it does

- live exchange rates from the central bank of türkiye (tcmb evds)
- cash flow forecasts for the next 30 / 60 / 90 days
- what-if scenarios for currency shocks on fx liabilities
- anomaly detection on daily cash flow
- ask questions about your finances in plain language

## research question

can a .net shop run these analyses without leaving its own ecosystem and still get results close to python? ml.net models (ssa and a calendar-aware regression) are compared against prophet on real daily cash flow data from 54 smes.

## tech stack

asp.net core · postgresql · redis · signalr · ml.net · microsoft agent framework · angular · docker

## repository structure

- `src/` – .net solution (api, domain, ml.net models)
- `client/` – angular frontend
- `ml-python/` – python / prophet baseline for the forecast comparison
- `experiments/` – small learning projects (ml.net sandbox)
- `docs/` – design decisions and report notes
