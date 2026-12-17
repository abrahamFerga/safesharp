#![allow(unused, non_snake_case)]
type Array = Box<[i32]>;
fn Make(length: i32) -> Array { vec![0; length as usize].into_boxed_slice() }
fn Fill(mut a: Array, value: i32) -> Array { let mut i = 0; while i < Length(&a) { a[i as usize] = value + i; i = i + 1; } a }
fn Total(a: Array) -> i32 { a.iter().sum() }
fn Length(a: &Array) -> i32 { a.len() as i32 }
fn Drop(a: Array) { }
fn Two(a: Array, b: Array) -> i32 { Length(&a) + Length(&b) }
fn Add(target: &mut i32, amount: i32) { *target = *target + amount; }
fn Read(value: &i32) -> i32 { *value }
fn Sum(a: &i32, b: &i32) -> i32 { *a + *b }
fn Swap(a: &mut i32, b: &mut i32) { let t = *a; *a = *b; *b = t; }
fn Bump(value: &mut i32) -> i32 { *value = *value + 1; *value }
/// Keeps a loan until the end of the scope, as C# scopes do in SafeSharp.
fn Hold<T>(reference: T) { }
fn Run() -> i32 {
    let mut round = 0;
    let mut result = 0;
    while round < 4 {
        let a = Make(round + 1);
        if round > 1 { result = result + Total(Fill(a, 0 - 1)); }
        round = round + 1;
    }
    return result + 3;
}
fn main() { std::process::exit(Run()); }
