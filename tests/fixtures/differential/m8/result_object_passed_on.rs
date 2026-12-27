#![allow(unused, non_snake_case)]
#[derive(Debug)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn boxed(value: i32) -> Box<Node> { Box::new(Node { Value: value, Next: None }) }
#[derive(Debug, Clone)]
struct Fault { Code: i32, Text: Option<String> }
fn Make(value: i32) -> Result<Box<Node>, i32> { if value < 0 { Err(value) } else { Ok(boxed(value)) } }
fn Double(value: i32) -> Result<Box<Node>, Fault> {
    let result = Make(value);
    if result.is_err() { return Err(Fault { Code: result.unwrap_err(), Text: Some(format!("no node of {}", value)) }); }
    let mut node = result.unwrap();
    node.Value *= 2;
    Ok(node)
}
fn Pass(value: i32, way: i32) -> Result<Box<Node>, Fault> {
    let result = Double(value);
    if way == 0 && result.is_err() { return result; }
    if way == 2 && result.is_err() { return Err(result.unwrap_err()); }
    match result { Ok(mut ok) => { ok.Next = Some(boxed(way)); Ok(ok) }, Err(err) => Err(err) }
}
fn Total(first: i32, second: i32) -> Result<i32, Fault> {
    let mut sum = 0;
    for value in first..=second {
        let result = Pass(value, value % 3);
        if result.is_err() { return Err(result.unwrap_err()); }
        sum += result.unwrap().Value;
    }
    Ok(sum)
}
fn main() { println!("{} {}", Total(1, 4).unwrap(), Total(-1, 4).unwrap_err().Code); }
