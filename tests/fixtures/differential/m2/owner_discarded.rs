#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Take(r#box: Box) -> i32 { r#box.Value }
fn Pass(r#box: Box) -> Box { r#box }
fn Make(value: i32) -> Box { let mut b = Box::default(); b.Value = value; b }
fn Run() -> i32 {
    Make(1);
    Box::default();
    let mut i = 0;
    while i < 7 { Pass(Make(i)); i = i + 1; }
    return i;
}
fn main() { std::process::exit(Run()); }
