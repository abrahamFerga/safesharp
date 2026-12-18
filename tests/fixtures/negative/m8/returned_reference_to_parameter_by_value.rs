#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Box { Value: i32 }
fn Larger<'a>(first: &'a mut Box, mut second: Box) -> &'a mut i32 {
    if first.Value >= second.Value {
        return &mut first.Value;
    }
    return &mut second.Value;
}
fn Run() -> i32 {
    let mut a = Box::default();
    a.Value = 1;
    return *Larger(&mut a, Box::default());
}
fn main() { std::process::exit(Run()); }
