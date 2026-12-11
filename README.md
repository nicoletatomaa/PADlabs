# Lab 3 PAD: Cache și reziliență (C# / .NET 8)

Sistem distribuit pentru entitatea **Employee** (angajați), construit pe lanțul:
client → Nginx → API Gateway (Ocelot) → 3 instanțe API → MongoDB (replica set) + Redis.

```
Client (Postman / curl)
   │
   ▼
Nginx :8081        smart proxy, păstrează conexiunile deschise (keepalive)
   │
   ▼
Ocelot Gateway     load balancing Round-Robin + circuit breaker (QoS / Polly)
   │
   ├──► api1 ─┐
   ├──► api2 ─┼──► Redis (cache + flag-ul JSON/XML comun tuturor instanțelor)
   └──► api3 ─┘
         │
         ▼
   MongoDB replica set rs0: mongo1 (primary), mongo2, mongo3 (secondary)
         ▲
   mongo-init (rs.initiate + seed.js)        mongo-backup (mongodump periodic)
```

---

## 1. Ce trebuie instalat

1. **Docker Desktop**, de pe https://www.docker.com/products/docker-desktop/.
   Pe Windows, la instalare lasă bifat **WSL 2**. După instalare pornește Docker Desktop și așteaptă până scrie „Engine running”.
2. **Postman** (opțional, pentru teste), de pe https://www.postman.com/downloads/.
3. **.NET 8 SDK** (opțional). E necesar doar dacă vrei să deschizi proiectul în Visual Studio sau Rider. Pentru rulare cu Docker nu e nevoie, pentru că build-ul se face în container.
4. **minikube** și **kubectl**, doar pentru bonusul Kubernetes (secțiunea 6).

Docker Desktop trebuie să aibă cel puțin **4 GB RAM** alocați (Settings → Resources), fiindcă rulează 3 noduri Mongo.

---

## 2. Pornirea proiectului

Deschide un terminal (PowerShell, CMD sau Git Bash) în folderul `Lab3`, unde se află `docker-compose.yml`, și rulează:

```bash
docker compose up --build -d
```

Prima pornire durează câteva minute: se descarcă imaginile și se compilează proiectele C#.

Verifică dacă a pornit totul:

```bash
docker compose ps
docker compose logs mongo-init
```

În log-ul `mongo-init` trebuie să apară:

```
Replica set rs0 inițializat
Seed: 500 angajați inserați.
```

Containerul `mongo-init` apare apoi cu statusul **Exited (0)**, ceea ce e corect: și-a terminat treaba. Toate celelalte containere trebuie să fie **running**.

Aplicația răspunde la **http://localhost:8081**.

Oprire:

```bash
docker compose down          # oprește containerele, datele rămân
docker compose down -v       # oprește și șterge datele (la următoarea pornire seed-ul rulează din nou)
```

> **Atenție la fișierele `.sh`.** Ele trebuie să rămână cu sfârșit de linie LF. Dacă le salvezi pe Windows cu CRLF, `mongo-init` dă eroare. În VS Code, colțul din dreapta-jos trebuie să arate „LF”.

---

## 3. Endpoint-uri

Toate rutele folosesc **entități (substantive)**. Acțiunea e dată de metoda HTTP, nu de URL.

| Metodă | Rută | Ce face |
|---|---|---|
| GET | `/api/employees` | listă cu filtre, sortare și paginare |
| GET | `/api/employees/{id}` | un angajat |
| POST | `/api/employees` | creează un angajat |
| PUT | `/api/employees/{id}` | modifică un angajat |
| DELETE | `/api/employees/{id}` | șterge un angajat |
| GET | `/api/settings/format` | formatul implicit curent (json/xml) |
| PUT | `/api/settings/format` | schimbă formatul implicit în timp real |

**Filtrele disponibile la GET `/api/employees`:**

| Parametru | Ce face |
|---|---|
| `name` | caută în nume și prenume, fără să țină cont de majuscule |
| `department` | IT, HR, Finance, Marketing, Sales, Logistics |
| `position` | ex. `Developer` |
| `minSalary`, `maxSalary` | interval de salariu |
| `hiredAfter`, `hiredBefore` | interval de angajare, ex. `2020-01-01` |
| `isActive` | `true` / `false` |
| `sortBy` | `lastName`, `firstName`, `salary`, `hireDate`, `department` |
| `sortDir` | `asc` / `desc` |
| `offset`, `limit` | paginare (limit între 1 și 100) |

**Header-e speciale în cerere:**

| Header | Valori | Efect |
|---|---|---|
| `X-Format` | `json` / `xml` | formatul răspunsului doar pentru această cerere |
| `Accept` | `application/xml` | la fel, varianta standard HTTP |
| `X-Priority` | `High` / `Normal` / `Low` | prioritatea cererii în coadă |

**Header-e speciale în răspuns:** `X-Instance` (ce instanță API a răspuns), `X-Thread-Id`, `X-Cache` (HIT / MISS / BYPASS), `X-Response-Format`, `X-Priority`, `X-Queue-Wait-Ms`.

---

## 4. Teste pentru demonstrație

Exemplele sunt cu `curl`. În **PowerShell** scrie `curl.exe` în loc de `curl`. Cel mai simplu e Postman: setezi metoda, URL-ul și header-ele, iar header-ele răspunsului le vezi în tab-ul **Headers**.

### 4.1 Filtre și paginare
```bash
curl -i "http://localhost:8081/api/employees?department=IT&minSalary=20000&sortBy=salary&sortDir=desc&offset=0&limit=5"
```

### 4.2 Cache Redis
Rulează aceeași cerere de două ori. Prima dată primești `X-Cache: MISS` (datele vin din Mongo), a doua oară `X-Cache: HIT` (datele vin din Redis). Cache-ul expiră după 60 de secunde și se invalidează la orice POST, PUT sau DELETE.

### 4.3 Load balancing Round-Robin
Repetă de mai multe ori un GET și urmărește `X-Instance`: răspunsurile vin pe rând de la `api1`, `api2`, `api3`.

### 4.4 Thread-uri
`X-Thread-Id` diferă între cereri. Fiecare cerere e procesată concurent, pe un thread din thread pool.

### 4.5 CRUD
**POST** `http://localhost:8081/api/employees`, cu Body → raw → JSON:
```json
{
  "firstName": "Nicoleta",
  "lastName": "Test",
  "email": "nicoleta.test@company.md",
  "department": "IT",
  "position": "Developer",
  "salary": 25000,
  "hireDate": "2026-09-01",
  "isActive": true
}
```
Răspunsul are status `201 Created`, header-ul `Location` și câmpul `id`. Cu acest `id` faci apoi:
- **GET** `/api/employees/{id}`
- **PUT** `/api/employees/{id}`, cu același tip de body și valori modificate
- **DELETE** `/api/employees/{id}`, care întoarce `204 No Content`

Dacă faci din nou POST cu același email, primești `409 Conflict`.

### 4.6 Bonus: JSON → XML în timp real (adapter)
Doar pentru o cerere:
```bash
curl "http://localhost:8081/api/employees?limit=2&format=xml"
```
Global, pentru toate instanțele, fără restart:
```bash
curl -X PUT http://localhost:8081/api/settings/format -H "Content-Type: application/json" -d "{\"format\":\"xml\"}"
```
De acum orice GET răspunde în XML. Revii cu `{"format":"json"}`.

### 4.7 Bonus: prioritizarea cererilor
Adaugă header-ul `X-Priority: High` sau `X-Priority: Low`. Când serverul are deja 8 cereri în lucru, cererile noi așteaptă în coadă, iar cele `High` sunt servite primele. Timpul de așteptare apare în `X-Queue-Wait-Ms`.
Ca să vezi efectul mai ușor, scade limita în `docker-compose.yml` (`Priority__MaxConcurrentRequests: "1"`) și trimite mai multe cereri simultan din Postman Runner.

### 4.8 Bonus: circuit breaker
Cazul în care cade Redis:
```bash
docker compose stop redis
```
API-ul continuă să răspundă, cu datele luate direct din Mongo. După 3 erori circuitul se deschide și răspunsurile au `X-Cache: BYPASS`. În log apare `Circuit OPEN`:
```bash
docker compose logs api1
```
```bash
docker compose start redis
```
După 15 secunde circuitul trece în HALF-OPEN, apoi în CLOSED.

Cazul în care cade o instanță API:
```bash
docker compose stop api2
```
Ocelot (QoS) deschide circuitul pe rută după 3 erori, timp de 10 secunde.

### 4.9 Replicare
```bash
docker compose stop mongo1
```
În câteva secunde mongo2 sau mongo3 devine primary, iar datele sunt în continuare disponibile. Starea replica set-ului o vezi cu:
```bash
docker compose exec mongo2 mongosh --quiet --eval "rs.status().members.map(m => m.name + ' ' + m.stateStr)"
```
Pornești nodul la loc cu `docker compose start mongo1`.

### 4.10 Bonus: backup
Containerul `mongo-backup` face `mongodump` la fiecare 5 minute și păstrează ultimele 5 arhive în folderul `backups/`.

Restaurare:
```bash
docker compose exec mongo-backup bash -c 'mongorestore --uri="$MONGO_URI" --gzip --archive=/backups/NUMELE_FISIERULUI.gz --drop'
```
Pentru `--uri` trebuie o conexiune spre primary. Dacă dă eroare de citire de pe secondary, folosește:
`--uri="mongodb://mongo1:27017,mongo2:27017,mongo3:27017/?replicaSet=rs0"`

---

## 5. Structura proiectului

```
Lab3/
├── docker-compose.yml          toate serviciile
├── nginx/nginx.conf            reverse proxy cu keepalive
├── mongo/init-replica.sh       inițializează replica set-ul rs0
├── mongo/seed.js               scriptul care populează baza (500 de angajați + indecși)
├── backup/backup.sh            backup periodic cu mongodump
├── backups/                    aici apar arhivele de backup
├── k8s/lab3.yaml               manifestele Kubernetes
├── k8s/ocelot.k8s.json         configurația Ocelot pentru Kubernetes
├── Gateway/                    API Gateway Ocelot
│   ├── Program.cs
│   └── ocelot.json             rute, Round-Robin, QoS
└── EmployeesApi/
    ├── Program.cs              DI, middleware, pornire
    ├── Models/                 Employee, EmployeeRequest, EmployeeFilter, PagedResult, ...
    ├── Repositories/           EmployeeRepository: acces MongoDB, filtre, CRUD
    ├── Caching/                RedisCache (cache-aside) + CircuitBreaker
    ├── Formatting/             adaptere JSON/XML + flag-ul de format
    ├── Priority/               PriorityGate (coadă cu prioritate) + middleware
    └── Controllers/            EmployeesController, SettingsController
```

---

## 6. Bonus: Kubernetes (minikube)

Comenzile sunt pentru PowerShell, în folderul `Lab3`. Varianta docker compose trebuie oprită înainte, pentru că nu încap amândouă în memorie.

```bash
docker compose down
minikube start --driver=docker --memory=4096 --cpus=4

# imaginile se construiesc cu Docker-ul normal și se încarcă în minikube
docker compose build
minikube image load lab3/employees-api:latest
minikube image load lab3/gateway:latest

kubectl create namespace lab3
kubectl -n lab3 create configmap mongo-scripts --from-file=mongo/
kubectl -n lab3 create configmap ocelot-config --from-file=ocelot.json=k8s/ocelot.k8s.json
kubectl -n lab3 create configmap nginx-config --from-file=nginx.conf=nginx/nginx.conf
kubectl apply -f k8s/lab3.yaml

kubectl -n lab3 get pods -w        # aștepți până toate sunt Running, iar mongo-init e Completed
```

Accesul se face prin:
```bash
minikube service nginx -n lab3 --url
```
Folosești URL-ul primit în loc de `http://localhost:8081`. Pe Windows, fereastra în care ai rulat comanda trebuie să rămână deschisă.

Data viitoare nu mai e nevoie de toți pașii: `minikube stop` păstrează clusterul, deci ajunge `docker compose down`, `minikube start`, apoi `minikube service nginx -n lab3 --url`.

Ce aduce Kubernetes în plus: `api` rulează cu 3 replici, iar Service-ul `api` le distribuie singur cererile. Distribuirea e aleatoare, nu strict pe rând, cum e Round-Robin-ul din docker compose. Pentru că Service-ul împarte conexiunile, nu cererile, în Kubernetes API-ul închide conexiunea după fiecare răspuns (`CloseConnections=true` în `k8s/lab3.yaml`). Fără asta, gateway-ul ar refolosi aceeași conexiune și toate cererile ar ajunge la un singur pod. `readinessProbe` pe `/health` scoate automat din rotație un pod căzut. Backup-ul rulează ca `CronJob`, din 30 în 30 de minute.

Scalare live:
```bash
kubectl -n lab3 scale deployment api --replicas=5
```

Ștergere:
```bash
kubectl delete namespace lab3
```

---

## 7. Probleme frecvente

| Problemă | Soluție |
|---|---|
| `port is already allocated` pe 8081 | schimbă în `docker-compose.yml` la nginx portul (ex. `"8082:80"`) și folosește localhost:8082 |
| `mongo-init` dă eroare cu `\r` sau `bad interpreter` | fișierele `.sh` au CRLF; salvează-le cu LF |
| API-urile nu pornesc | `docker compose logs mongo-init`; API-urile pornesc doar după ce seed-ul s-a terminat cu succes |
| `502 Bad Gateway` imediat după pornire | API-urile încă pornesc; mai încearcă după câteva secunde |
| vrei date noi de la zero | `docker compose down -v`, apoi `docker compose up --build -d` |
| eroare la `dotnet restore` în build | verifică internetul; build-ul descarcă pachetele NuGet |

---

## 8. Răspunsuri pentru susținere

**De ce rutele nu au verbe?** REST lucrează cu resurse (entități). `GET /api/employees/5` înseamnă „citește angajatul 5”, iar verbul îl dă metoda HTTP. O rută ca `/getEmployee` amestecă acțiunea în URL.

**Unde sunt thread-urile?** Kestrel procesează fiecare cerere HTTP concurent, pe un thread din thread pool (aceeași idee ca thread-per-request). Datele comune sunt protejate astfel:
- cu `lock` în `PriorityGate` și în `CircuitBreaker`;
- cu `ConcurrentDictionary` (colecție thread-safe) în `XmlFormatAdapter`;
- cu `volatile` în `FormatSettings`.

`MongoClient` și `ConnectionMultiplexer` sunt thread-safe și sunt folosite ca singleton.

**Câte instanțe de API și câte baze de date?** Sunt 3 instanțe API și 3 noduri MongoDB într-un replica set.

**De ce avem nevoie de mai multe baze de date?** Pentru replicare:
- **Disponibilitate:** dacă primary-ul cade, secundarele aleg automat un nou primary (failover).
- **Fără pierdere de date:** fiecare nod are o copie completă.
- **Distribuirea citirilor:** citirile pot merge pe secundare (`readPreference=secondaryPreferred`), iar scrierile merg doar pe primary.

**Cum funcționează cache-ul?** Modelul e cache-aside:
1. API-ul caută întâi în Redis.
2. Dacă nu găsește (MISS), citește din Mongo și salvează rezultatul în Redis cu TTL de 60 de secunde.
3. La scriere se șterge cheia angajatului, iar pentru liste crește o versiune, așa că listele vechi nu mai sunt folosite.

**Ce face Ocelot și ce face Nginx?**
- **Ocelot** e API Gateway-ul: rutare, load balancing Round-Robin între cele 3 API-uri și circuit breaker per rută (QoS cu Polly).
- **Nginx** e punctul de intrare: reverse proxy și smart proxy, care păstrează conexiunile deschise spre gateway (`keepalive 32`, `proxy_http_version 1.1`).

**Adapter JSON/XML.** Controller-ele întorc obiecte. `FormatAdapterFilter` alege adaptorul (`JsonFormatAdapter` sau `XmlFormatAdapter`, ambele implementează `IFormatAdapter`) în ordinea:
1. `?format=`
2. `X-Format`
3. `Accept`
4. flag-ul global din Redis

Flag-ul se schimbă prin `PUT /api/settings/format` și se aplică imediat pe toate instanțele.

**Circuit breaker.** Are trei stări:
- **Closed:** cererile spre Redis trec normal.
- **Open:** după 3 eșecuri consecutive nu se mai apelează Redis timp de 15 secunde, iar API-ul merge direct la Mongo.
- **Half-Open:** se încearcă o singură cerere de test. Dacă reușește, circuitul se închide; dacă nu, se redeschide.

Așa, un Redis căzut nu blochează fiecare cerere cu timeout-uri.

**Prioritizare.** `PriorityGate` permite maximum N cereri procesate simultan. Celelalte așteaptă într-o `PriorityQueue`, ordonată după prioritatea din header-ul `X-Priority` (High < Normal < Low), iar la prioritate egală după ordinea sosirii.

**Backup.** `mongodump` rulează periodic de pe un nod secondary, ca să nu încarce primary-ul. Se păstrează ultimele 5 arhive, iar restaurarea se face cu `mongorestore`.

**Limitare cunoscută.** Ocelot nu verifică dacă instanțele sunt sănătoase. Când un API cade, partea lui de cereri dă eroare până se deschide circuitul. În Kubernetes problema dispare, pentru că `readinessProbe` scoate pod-ul din Service.
