#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    let a;
    let b;
    let mut i = 0;
    if i == 0 { a = Make(20); } else { a = Make(30); }
    if i == 0 { b = Make(1); i = b.Value; }
    return a.Value + i;
}
fn main() { std::process::exit(Run()); }
