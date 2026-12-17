#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32, Other: i32, Flag: bool }
fn Add(target: &mut i32, amount: i32) { *target = *target + amount; }
fn AddTo(amount: i32, target: &mut i32) -> i32 { *target = *target + amount; *target }
fn Accumulate(target: &mut i32, source: &i32) { *target = *target + *source; }
fn Read(value: &i32) -> i32 { *value }
fn Sum(a: &i32, b: &i32) -> i32 { *a + *b }
fn Swap(a: &mut i32, b: &mut i32) { let t = *a; *a = *b; *b = t; }
fn Bump(value: &mut i32) -> i32 { *value = *value + 1; *value }
fn Flip(flag: &mut bool) -> bool { *flag = !*flag; *flag }
fn Take(b: Box) -> i32 { b.Value }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
/// Keeps a loan until the end of the scope, as C# scopes do in SafeSharp.
fn Hold<T>(reference: T) { }
fn Run() -> i32 {
    let mut x = 7;
    let mut y = 9;
    Swap(&mut x, &mut y);
    let mut a = Make(1);
    let mut b = Make(2);
    Swap(&mut a.Value, &mut b.Value);
    Accumulate(&mut x, &y);
    if a.Value != 2 || b.Value != 1 { return 1; }
    return x * 6 + b.Value;
}
fn main() { std::process::exit(Run()); }
