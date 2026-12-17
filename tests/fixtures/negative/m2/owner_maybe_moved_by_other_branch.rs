#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let a = Make(3);
    let mut r = 0;
    if a.Value > 1 { r = 1; } else { let b = a; r = b.Value; }
    return Take(a);
}
fn main() { std::process::exit(Run()); }
