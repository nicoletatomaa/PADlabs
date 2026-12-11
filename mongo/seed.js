const d = db.getSiblingDB("warehouse");

if (d.employees.countDocuments() > 0) {
  print("Seed: colecția are deja date.");
  quit(0);
}

const firstNames = ["Ion", "Maria", "Andrei", "Elena", "Mihai", "Ana", "Victor", "Cristina", "Dumitru", "Irina", "Alexandru", "Natalia", "Sergiu", "Olga", "Vlad", "Daniela"];
const lastNames = ["Popescu", "Rusu", "Ceban", "Munteanu", "Ciobanu", "Lungu", "Rotaru", "Cojocaru", "Turcanu", "Moraru", "Bivol", "Sandu", "Caraman", "Grosu"];
const positions = {
  IT: ["Developer", "QA Engineer", "DevOps", "Team Lead"],
  HR: ["Recruiter", "HR Manager"],
  Finance: ["Accountant", "Financial Analyst"],
  Marketing: ["Marketing Specialist", "Content Manager"],
  Sales: ["Sales Manager", "Account Executive"],
  Logistics: ["Warehouse Operator", "Logistics Coordinator"]
};
const departments = Object.keys(positions);

function pick(arr) { return arr[Math.floor(Math.random() * arr.length)]; }
function randInt(min, max) { return min + Math.floor(Math.random() * (max - min + 1)); }

const docs = [];
for (let i = 1; i <= 500; i++) {
  const fn = pick(firstNames);
  const ln = pick(lastNames);
  const dep = pick(departments);
  docs.push({
    firstName: fn,
    lastName: ln,
    email: `${fn}.${ln}.${i}@company.md`.toLowerCase(),
    department: dep,
    position: pick(positions[dep]),
    salary: NumberDecimal(String(randInt(8000, 50000))),
    hireDate: new Date(Date.UTC(randInt(2015, 2026), randInt(0, 11), randInt(1, 28))),
    isActive: Math.random() > 0.1
  });
}

d.employees.insertMany(docs);
d.employees.createIndex({ email: 1 }, { unique: true });
d.employees.createIndex({ department: 1, salary: 1 });
d.employees.createIndex({ lastName: 1 });
d.employees.createIndex({ hireDate: 1 });

print(`Seed: ${docs.length} angajați inserați.`);
