#![allow(unused, non_snake_case)]
#[derive(Clone, Copy, Default)]
struct Pair { A: i32, B: i32, Flag: bool }
fn Make(a: i32, b: i32) -> Pair { let mut p = Pair::default(); p.A = a; p.B = b; p }
fn Swap(mut p: Pair) -> Pair { let t = p.A; p.A = p.B; p.B = t; p }
fn Total(p: Pair) -> i32 { if p.Flag { return p.A + p.B + 100; } p.A + p.B }
fn AddTo(target: &mut i32, amount: i32) -> i32 { *target = *target + amount; *target }
fn Sum(a: &i32, b: &i32) -> i32 { *a * 10 + *b }
fn Mix(target: &mut i32, p: Pair) -> i32 { *target = *target + p.B; *target }
fn Field(a: &mut i32) -> &mut i32 { a }
fn Run() -> i32 {
    return 0;
}
fn main() { std::process::exit(Run()); }
