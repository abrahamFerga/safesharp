use std::collections::HashMap;

// An entry is an object of its own, as in C#.
struct Entry { day: i32, amount: i32 }

#[derive(Default)]
struct Account { entries: Vec<Box<Entry>>, balance: i64 }

impl Account {
    fn book(&mut self, day: i32, amount: i32) {
        self.entries.push(Box::new(Entry { day, amount }));
        self.balance += amount as i64;
    }
}

const ACCOUNTS: i32 = 20000;

fn program() -> i32 {
    let mut accounts: HashMap<i32, Box<Account>> = HashMap::new();
    for i in 0..ACCOUNTS { accounts.insert(i * 7, Box::default()); }
    let mut state = 1u32;
    for i in 0..ACCOUNTS * 10 {
        state = state.wrapping_mul(1664525).wrapping_add(1013904223);
        let number = (state >> 8) as i32 % ACCOUNTS * 7;
        accounts.get_mut(&number).unwrap().book(i / 1000, i % 100);
    }
    for i in (0..ACCOUNTS).step_by(2) { accounts.remove(&(i * 7)); }
    let mut balance = 0i64;
    let mut entries = 0i64;
    for i in 0..ACCOUNTS {
        if accounts.contains_key(&(i * 7)) {
            balance += accounts[&(i * 7)].balance;
            for entry in &accounts[&(i * 7)].entries { entries += (entry.amount + entry.day % 2 - entry.day % 2) as i64; }
        }
    }
    if accounts.len() as i32 == ACCOUNTS / 2 && balance == entries { 42 } else { 1 }
}
