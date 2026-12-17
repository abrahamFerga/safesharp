#![allow(unused, non_snake_case)]
struct Account { Balance: i32, Fee: i32 }
fn Add(target: &mut i32, amount: i32) { *target += amount; }
fn Deposit(account: &mut Account, amount: i32) { Add(&mut account.Balance, amount); Charge(account); }
fn Charge(account: &mut Account) { let fee = &mut account.Fee; Add(fee, 1); *fee += 1; account.Balance -= 2; }
fn Read(account: &Account) -> i32 { account.Balance * 10 + account.Fee }
fn Forward(account: &Account) -> i32 { Read(account) }
fn Show(account: &mut Account) -> i32 { Deposit(account, 5); Forward(account) }
fn main() {
    let mut account = Account { Balance: 0, Fee: 0 };
    Deposit(&mut account, 10);
    let alias = &mut account;
    Deposit(alias, 1);
    std::process::exit(Show(alias));
}
