#![allow(unused, non_snake_case)]
struct Box { Value: i32 }
fn Take(b: &mut Box) -> Box { return *b; }
fn main() {
    let mut a = Box { Value: 0 };
    std::process::exit(Take(&mut a).Value);
}
