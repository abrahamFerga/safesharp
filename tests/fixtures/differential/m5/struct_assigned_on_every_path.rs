#![allow(unused, non_snake_case)]
#[derive(Default, Clone, Copy)]
struct Pair { A: i32, B: i32, Flag: bool }
fn Make(a: i32, b: i32) -> Pair { let mut p = Pair::default(); p.A = a; p.B = b; p }
fn Swap(mut p: Pair) -> Pair { let t = p.A; p.A = p.B; p.B = t; p }
fn Total(p: Pair) -> i32 { if p.Flag { return p.A + p.B + 100; } p.A + p.B }
fn AddTo(target: &mut i32, amount: i32) -> i32 { *target = *target + amount; *target }
fn Sum(a: &i32, b: &i32) -> i32 { *a * 10 + *b }
fn Mix(target: &mut i32, p: Pair) -> i32 { *target = *target + p.B; *target }
/// Keeps a loan until the end of the scope, as C# scopes do in SafeSharp.
fn Hold<T>(reference: T) { }
fn Run() -> i32 {
    let mut i = 0;
    let mut sum = 0;
    while i < 2 {
        let p: Pair;
        if i == 0 { p = Make(3, 4); } else { p = Swap(Make(8, 10)); }
        sum = sum + p.A + p.B;
        i = i + 1;
    }
    return sum;
}
fn main() { std::process::exit(Run()); }
