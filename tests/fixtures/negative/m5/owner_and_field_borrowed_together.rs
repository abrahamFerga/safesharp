#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn Set(b: &mut Box, value: &mut i32) { *b = Box { Value: 0 }; *value = 1; }
fn main() {
    let mut a = Box { Value: 0 };
    Set(&mut a, &mut a.Value);
    std::process::exit(a.Value);
}
