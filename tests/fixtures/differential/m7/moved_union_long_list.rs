#![allow(unused, non_snake_case)]
struct End { Code: i32 }
struct Cell { Value: i32, Next: List }
struct Named { Far: Option<Box<Far>>, Name: Option<String> }
struct Far { Value: i32, Back: List }
enum List { End(End), Cell(Box<Cell>), Named(Named) }
impl List { fn First(&self) -> i32 { match self { List::Cell(c) => c.Value, List::Named(n) => n.Far.as_ref().map_or(-1, |f| f.Value), List::End(e) => e.Code } } }
fn end(code: i32) -> List { List::End(End { Code: code }) }
fn Build(count: i32) -> List { let mut list = end(0); for i in 0..count { list = List::Cell(Box::new(Cell { Value: i, Next: list })); } list }
fn BuildMixed(count: i32) -> List {
    let mut list = end(3);
    for i in 0..count {
        if i % 2 == 0 { list = List::Cell(Box::new(Cell { Value: i, Next: list })); }
        else { list = List::Named(Named { Far: Some(Box::new(Far { Value: i, Back: list })), Name: Some("far".to_string()) }); }
    }
    list
}
fn Consume(mut list: List) -> i64 { let mut sum = 0; while let List::Cell(cell) = list { sum += cell.Value as i64; list = cell.Next; } sum }
fn ConsumeMixed(mut list: List) -> i64 {
    let mut sum = 0;
    loop {
        match list {
            List::Cell(cell) => { sum += cell.Value as i64; list = cell.Next; }
            List::Named(Named { Far: Some(far), .. }) => { sum += far.Value as i64 * 2; list = far.Back; }
            _ => return sum * 10 + list.First() as i64,
        }
    }
}
fn Reverse(mut list: List) -> List {
    let mut done = end(0);
    while let List::Cell(mut cell) = list { list = cell.Next; cell.Next = done; done = List::Cell(cell); }
    done
}
fn main() {
    let mut list = Reverse(Build(100));
    print!("{}\r\n", list.First());
    print!("{}\r\n", Consume(list));
    print!("{}\r\n", ConsumeMixed(BuildMixed(100)));
    list = Build(100);
    list = end(7);
    print!("{}\r\n", list.First());
}
