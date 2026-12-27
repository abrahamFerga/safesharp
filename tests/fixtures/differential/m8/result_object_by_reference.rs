#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
type R = Result<Box<Node>, i32>;
fn Make(value: i32) -> R { if value < 0 { Err(value) } else { Ok(boxed(value)) } }
fn TryMake(value: i32, result: &mut R) -> bool { *result = Make(value); result.is_ok() }
fn Exchange(result: &mut R, value: i32) -> Box<Node> { std::mem::replace(result, Make(value)).unwrap() }
fn Swap(a: &mut R, b: &mut R) { std::mem::swap(a, b); }
fn Look(result: &R) -> i32 { if let Ok(ok) = result { ok.Value } else { -100 } }
fn Content(result: &mut R) -> &mut Box<Node> { if result.is_err() { *result = Make(77); } result.as_mut().unwrap() }
fn main() {
    let mut result = Err(0);
    if TryMake(5, &mut result) { println!("{}", Exchange(&mut result, 6).Value); }
    Content(&mut result).Value = 60;
    let mut other = Make(-1);
    Content(&mut other).Value += 1;
    Swap(&mut result, &mut other);
    println!("{} {}", Look(&result), Look(&other));
    let reference = &mut other;
    *reference = Make(-8);
}
