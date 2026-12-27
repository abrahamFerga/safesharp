#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
fn Raise(value: &mut i32) { *value += 10; }
fn Change(result: &mut Result<Box<Node>, i32>) { if let Ok(ok) = result { ok.Value += 1; } }
fn main() {
    let mut result: Result<Box<Node>, i32> = Ok(boxed(1));
    if let Ok(ok) = &mut result {
        ok.Value = 5;
        Raise(&mut ok.Value);
        { let value = &mut ok.Value; *value *= 2; }
        ok.Next = Some(boxed(6));
        ok.Next.as_mut().unwrap().Value += 1;
    }
    Change(&mut result);
    if let Ok(again) = &result { println!("{}", again.Next.as_ref().map_or(0, |n| n.Value)); }
    println!("{}", result.unwrap().Value);
    let mut option = Some(vec![1, 2]);
    if let Some(some) = &mut option { some.push(3); some[0] = 7; }
    println!("{}", option.unwrap().len());
    let mut failed: Result<i32, Box<Node>> = Err(boxed(3));
    if let Err(err) = &mut failed { err.Value += 1; }
    println!("{}", failed.unwrap_err().Value);
}
