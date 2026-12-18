#![allow(unused, non_snake_case)]
struct Box { Value: i32, Other: i32, Flag: bool }
fn F(p: &mut i32) -> &mut i32 { p }
fn Read(value: &i32) -> i32 { *value }
fn Add(target: &mut i32, amount: i32) { *target = *target + amount; }
fn Run() -> i32 {
    let mut x = 1;
    return *F(&mut x);
}
fn main() { std::process::exit(Run()); }
