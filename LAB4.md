# Lab 4: CI/CD, Cloud (MonsterASP + Render + Atlas) și server MCP

## Ce conține proiectul

| Notă | Cerință | Unde e |
|---|---|---|
| 7 | 5 unit tests | `EmployeesApi.Tests/Unit/UnitTests.cs` |
| 7 | 5 integration tests (MongoDB + Redis reale, în Docker) | `EmployeesApi.Tests/Integration/` |
| 7 | CI: build + teste la fiecare push | `.github/workflows/ci-cd.yml`, job `build-and-test` |
| 7 | CD: deploy automat doar dacă testele trec | același fișier, job `deploy` |
| 8 | Cloud: API, Gateway și baza de date separate | API pe MonsterASP, Gateway pe Render, DB în MongoDB Atlas |
| 9 | CI/CD cu teste care face deploy în cloud | `ci-cd.yml` (`deploy` are `needs: build-and-test`) |
| 10 | Server MCP local, un tool pentru fiecare endpoint | `EmployeesMcp/` (SDK `ModelContextProtocol` 2.4.1) |

## Diagrama sistemului

```mermaid
flowchart LR
    dev[Developer] -- git push --> gh[(GitHub repo<br/>branch main)]
    gh --> ci[GitHub Actions<br/>build + 5 unit + 5 integration]
    ci -- teste OK --> cd[GitHub Actions<br/>job deploy]
    ci -. teste picate .-> stop[deploy oprit]

    subgraph MonsterASP [MonsterASP.NET - IIS, Germania]
        api[EmployeesApi<br/>.NET 8<br/>employees-api-lab4.runasp.net]
    end

    subgraph Render [Render - container Docker, Frankfurt]
        gw[Gateway<br/>Ocelot]
    end

    subgraph Atlas [MongoDB Atlas]
        db[(Cluster M0<br/>baza warehouse)]
    end

    cd -- Web Deploy --> api
    cd -- Deploy Hook --> gw

    client[Postman / browser] -- HTTP --> gw
    gw -- /api/* --> api
    api -- mongodb+srv --> db

    subgraph Local [Calculatorul tău]
        claude[Claude Desktop] -- stdio --> mcp[EmployeesMcp<br/>7 tool-uri]
    end
    mcp -- HTTP --> gw
```

Redis e opțional în cloud. Fără el, API-ul merge în continuare: circuit breaker-ul din Lab 3 se deschide și cererile merg direct în MongoDB (header `X-Cache: BYPASS`).

## Testele

```powershell
dotnet test EmployeesApi.Tests
```

Testele de integrare pornesc singure MongoDB și Redis în Docker (Testcontainers), deci Docker Desktop trebuie să fie pornit.

**Unit** (clase izolate):
1. CircuitBreaker se deschide după 3 eșecuri și nu mai apelează Redis
2. CircuitBreaker trece în HalfOpen după timp și se închide la succes
3. PriorityGate eliberează întâi cererea High, chiar dacă a venit după Low
4. XmlFormatAdapter produce XML cu rădăcina `<employee>`
5. EmployeeRequest.ToEntity curăță spațiile și face email-ul cu litere mici

**Integration** (HTTP real prin tot API-ul):
1. POST creează angajatul, iar GET îl întoarce
2. GET pe un id inexistent dă 404
3. POST cu email duplicat dă 409 (index unic în MongoDB)
4. PUT schimbă salariul, DELETE șterge, iar apoi GET dă 404
5. A doua cerere GET identică vine din cache-ul Redis (`X-Cache: HIT`)

## Configurare cloud (o singură dată)

### 1. MongoDB Atlas (baza de date)
1. Cont pe https://www.mongodb.com/cloud/atlas și un cluster **M0 Free** (poți alege Azure sau AWS, regiunea Frankfurt, aproape de MonsterASP).
2. **Database Access**: creezi un utilizator cu parolă.
3. **Network Access**: adaugi `0.0.0.0/0`, pentru că MonsterASP și Render nu au IP fix.
4. **Connect > Drivers**: copiezi connection string-ul `mongodb+srv://user:parola@cluster.xxxxx.mongodb.net/`.

La pornire, API-ul creează singur indecșii (inclusiv cel unic pe email). Baza e goală la început. Datele de test le adaugi din Postman sau din Claude prin MCP. Poți încărca și datele din `mongo/seed.js`, cu `mongosh "<connection string>" mongo/seed.js`.

### 2. MonsterASP (API)
1. Cont gratuit pe https://www.monsterasp.net și un site Free, de exemplu `employees-api-lab4.runasp.net`, fără aplicație exemplu.
2. **Deploy > Visual Studio access > WebDeploy: Enabled**. Notezi Server, Site, Login și Password.

### 3. Render (Gateway)
Planul Free MonsterASP are un singur site pe cont, deci gateway-ul rulează pe Render, ca container Docker construit din `Gateway/Dockerfile`.
1. Cont pe https://render.com, cu **Sign up with GitHub**.
2. **New > Web Service**, alegi repo-ul și completezi:
   - **Name**: `pad-lab4-gateway`
   - **Language**: Docker
   - **Branch**: `main`
   - **Region**: Frankfurt
   - **Root Directory**: `Gateway`
   - **Instance Type**: Free
   - **Environment Variables**: `OCELOT_API_URL` = `http://employees-api-lab4.runasp.net`
3. După creare: **Settings > Build & Deploy > Auto-Deploy: Off** (sau „On commit” dezactivat), ca deploy-ul să vină doar din GitHub Actions, după teste.
4. **Settings > Deploy Hook**: copiezi URL-ul. El devine secretul `RENDER_DEPLOY_HOOK_URL`.
5. Adresa gateway-ului e de forma `https://pad-lab4-gateway.onrender.com`.

Gateway-ul citește portul din variabila `PORT` (o setează Render) și, când există `OCELOT_API_URL`, trimite toate rutele la API-ul din cloud, nu la `api1/api2/api3` din docker-compose. Pe planul gratuit, Render oprește serviciul după 15 minute fără trafic, iar prima cerere după aceea durează cam un minut.

### 4. GitHub: Settings > Secrets and variables > Actions

**Secrets:**

| Nume | Valoare |
|---|---|
| `MONGO_CONNECTION` | connection string-ul din Atlas |
| `REDIS_CONNECTION` | opțional, ex. de la Upstash: `host:port,password=...,ssl=true` |
| `API_SITE_NAME` | `siteXXXX` (site-ul API) |
| `API_SERVER` | `https://siteXXXX.siteasp.net:8172` |
| `API_USERNAME` | login-ul Web Deploy |
| `API_PASSWORD` | parola Web Deploy |
| `RENDER_DEPLOY_HOOK_URL` | Deploy Hook-ul serviciului Render |

**Variables** (tab-ul Variables):

| Nume | Valoare |
|---|---|
| `GATEWAY_URL` | `https://pad-lab4-gateway.onrender.com` (folosit de smoke test la final) |

După asta, fiecare `git push` pe `main` rulează testele și, dacă trec, urcă API-ul pe MonsterASP, pornește deploy-ul gateway-ului pe Render și verifică printr-o cerere că aplicația răspunde.

## Serverul MCP (nota 10)

Rulează local, pe stdio. Claude Desktop îl pornește ca proces. Fiecare tool apelează un endpoint prin gateway:

| Tool | Endpoint |
|---|---|
| `list_employees` | `GET /api/employees` (filtre, sortare, paginare) |
| `get_employee` | `GET /api/employees/{id}` |
| `create_employee` | `POST /api/employees` |
| `update_employee` | `PUT /api/employees/{id}` |
| `delete_employee` | `DELETE /api/employees/{id}` |
| `get_response_format` | `GET /api/settings/format` |
| `set_response_format` | `PUT /api/settings/format` |

### Instalare în Claude Desktop
1. Compilezi serverul:
   ```powershell
   dotnet publish EmployeesMcp -c Release -o publish-mcp
   ```
2. În Claude Desktop: **Settings > Developer > Edit Config**, apoi adaugi în `claude_desktop_config.json`:
   ```json
   {
     "mcpServers": {
       "employees-api": {
         "command": "dotnet",
         "args": ["C:\\Users\\nicol\\source\\New folder\\Lab3\\publish-mcp\\EmployeesMcp.dll"],
         "env": { "EMPLOYEES_API_URL": "https://pad-lab4-gateway.onrender.com" }
       }
     }
   }
   ```
   `EMPLOYEES_API_URL` e adresa gateway-ului: cea din cloud, sau `http://localhost:8081` pentru docker-compose.
3. Repornești Claude Desktop. Serverul `employees-api` apare la **Connectors**, cu cele 7 tool-uri.

Exemple pentru demo: „Câți angajați sunt în IT?”, „Adaugă-l pe Ion Rusu în HR cu salariul 18000”, „Schimbă formatul răspunsurilor în XML”.
