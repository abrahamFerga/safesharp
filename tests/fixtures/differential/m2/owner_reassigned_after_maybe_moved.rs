#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let mut a = Make(3);
    let mut r = 0;
    if a.Value < 10 { r = Take(a); }
    a = Make(5);
    return r + a.Value;
}
fn main() { std::process::exit(Run()); }
